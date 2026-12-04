using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Requests.Domain;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Requests.Data;

/// <summary>El reporte de «no terminado» tal como lo entrega la ruta interna a Identidad (spec 053): identificadores, texto y fecha.</summary>
internal sealed record NotFinishedReportRecord(string VisitId, string ClientId, string TechnicianUserId, string Text, DateTime CreatedAtUtc);

/// <summary>Lo que hizo el técnico en una visita terminada, con el permiso vigente del cliente: de aquí se publica, se retira y se muestra al cliente.</summary>
internal sealed record FinishedWorkRecord(
    ObjectId VisitId, string TechnicianUserId, ObjectId TechnicianId, string State, bool Permission, string Description, IReadOnlyList<string> PhotoIds, DateTime FinishedAtUtc);

/// <summary>
/// Cierre de la visita (spec 050, VIS-09 a VIS-11): terminar con fotos, reporte de «no terminado» y permiso de fotos. Cada cambio es una actualización condicionada por el estado
/// y se escribe junto con su evento del buzón (y las tareas de cierre, si corresponde) en la misma transacción; los eventos solo llevan identificadores (R-32). Dos peticiones
/// simultáneas no pueden ganar las dos. Único punto del módulo con acceso a MongoDB para estas operaciones.
/// </summary>
internal sealed class VisitCloseStore(
    [FromKeyedServices(RequestsModuleExtensions.ModuleKey)] IMongoDatabase database,
    IOutbox outbox)
{
    private const string _stateField = "estado";
    private const string _updatedField = "actualizadoEn";
    private const string _permissionField = "permisoPublicarFotos";

    private IMongoCollection<BsonDocument> Visits => database.GetCollection<BsonDocument>(ChoiceStore.VisitsCollection);

    /// <summary>
    /// Termina la visita <c>en_curso</c> con lo que hizo y sus fotos (privadas), escribe <c>VisitaTerminada</c> y programa <c>CerrarPeriodoDeOpinion</c> (30 días) y
    /// <c>CerrarReporteDeNoTerminado</c> (7 días) en la misma transacción. No hay confirmación del cliente. <see langword="false"/> si la visita ya no estaba <c>en_curso</c>.
    /// </summary>
    public Task<bool> FinishAsync(VisitRecord visit, string description, string? recommendation, IReadOnlyList<string> photoIds, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visit);
        return MarketTransactions.RunAsync(database, async (transaction, token) =>
        {
            var work = new BsonDocument { { "descripcion", description }, { "fotos", new BsonArray(photoIds) } };
            if (recommendation is not null)
            {
                work.Add("recomendacion", recommendation);
            }

            var changed = await Visits.UpdateOneAsync(
                transaction,
                Builders<BsonDocument>.Filter.Eq("_id", visit.Id) & Builders<BsonDocument>.Filter.Eq(_stateField, VisitRules.InProgress),
                // El permiso solo vale para fotos que el cliente pudo ver: uno dado antes de que existieran no se conserva.
                Builders<BsonDocument>.Update.Set(_stateField, VisitCloseRules.Finished).Set("terminadaEn", nowUtc).Set("trabajo", work).Unset(_permissionField).Set(_updatedField, nowUtc),
                cancellationToken: token);
            if (changed.MatchedCount != 1)
            {
                return false;
            }

            await SolicitudDeLaVisita.FinishAsync(database, transaction, visit.RequestId, nowUtc, token);
            await outbox.AddAsync(transaction, OutboxMessage.Create(VisitCloseRules.FinishedEvent, visit.Id.ToString(), VisitStore.Identifiers(visit), nowUtc), token);
            var tasks = new TareasProgramadasStore(database);
            await tasks.ScheduleByKeyAsync(transaction, VisitCloseRules.CloseOpinionTask, visit.Id.ToString(), nowUtc + VisitCloseRules.OpinionPeriod, nowUtc, token);
            await tasks.ScheduleByKeyAsync(transaction, VisitCloseRules.CloseReportTask, visit.Id.ToString(), nowUtc + VisitCloseRules.ReportWindow, nowUtc, token);
            return true;
        }, false, cancellationToken);
    }

    /// <summary>
    /// Guarda el reporte de «no terminado» de una visita <c>terminada</c> dentro de los 7 días y sin reporte previo (una sola vez), en revisión, y escribe
    /// <c>ReporteNoTerminadoCreado</c> con identificadores, sin el texto (R-32). <see langword="false"/> si el plazo pasó, ya se reportó o la ganó otra petición.
    /// </summary>
    public Task<bool> ReportNotFinishedAsync(VisitRecord visit, string text, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visit);
        return MarketTransactions.RunAsync(database, async (transaction, token) =>
        {
            var filter = Builders<BsonDocument>.Filter;
            var changed = await Visits.UpdateOneAsync(
                transaction,
                filter.Eq("_id", visit.Id) & filter.Eq(_stateField, VisitCloseRules.Finished) & filter.Exists("reporteNoTerminado", false) & filter.Gte("terminadaEn", nowUtc - VisitCloseRules.ReportWindow),
                Builders<BsonDocument>.Update
                    .Set("reporteNoTerminado", new BsonDocument { { "texto", text }, { _stateField, VisitCloseRules.UnderReview }, { "en", nowUtc } })
                    .Set(_updatedField, nowUtc),
                cancellationToken: token);
            if (changed.MatchedCount != 1)
            {
                return false;
            }

            await outbox.AddAsync(transaction, OutboxMessage.Create(VisitCloseRules.NotFinishedEvent, visit.Id.ToString(), VisitStore.Identifiers(visit), nowUtc), token);
            return true;
        }, false, cancellationToken);
    }

    /// <summary>
    /// El reporte de «no terminado» de la visita con lo que Identidad necesita para abrirlo en la cola del panel (spec 053): los identificadores de las dos personas y el texto. Solo lo lee la ruta
    /// interna; <see langword="null"/> si la visita no existe o no tiene reporte.
    /// </summary>
    public async Task<NotFinishedReportRecord?> FindNotFinishedReportAsync(ObjectId visitId, CancellationToken cancellationToken)
    {
        var found = await Visits
            .Find(Builders<BsonDocument>.Filter.Eq("_id", visitId) & Builders<BsonDocument>.Filter.Exists("reporteNoTerminado"))
            .Project(Builders<BsonDocument>.Projection.Include("clienteId").Include("tecnicoUsuarioId").Include("reporteNoTerminado"))
            .Limit(1)
            .ToListAsync(cancellationToken);
        if (found.Count == 0)
        {
            return null;
        }

        var report = found[0]["reporteNoTerminado"].AsBsonDocument;
        return new NotFinishedReportRecord(visitId.ToString(), found[0]["clienteId"].AsString, found[0]["tecnicoUsuarioId"].AsString, report["texto"].AsString, report["en"].ToUniversalTime());
    }

    /// <summary>El trabajo de una visita que ya se terminó; <see langword="null"/> si no existe o nunca se terminó.</summary>
    public async Task<FinishedWorkRecord?> FindWorkAsync(ObjectId visitId, CancellationToken cancellationToken)
    {
        var found = await Visits
            .Find(Builders<BsonDocument>.Filter.Eq("_id", visitId) & Builders<BsonDocument>.Filter.Exists("trabajo"))
            .Limit(1)
            .ToListAsync(cancellationToken);
        if (found.Count == 0)
        {
            return null;
        }

        var visit = found[0];
        var work = visit["trabajo"].AsBsonDocument;
        return new FinishedWorkRecord(
            visitId,
            visit["tecnicoUsuarioId"].AsString,
            visit["tecnicoId"].AsObjectId,
            visit[_stateField].AsString,
            visit.GetValue(_permissionField, false).ToBoolean(),
            work.GetValue("descripcion", string.Empty).AsString,
            work.TryGetValue("fotos", out var photos) ? [.. photos.AsBsonArray.Select(photo => photo.AsString)] : [],
            visit.GetValue("terminadaEn", BsonNull.Value) is { IsValidDateTime: true } finished ? finished.ToUniversalTime() : visitId.CreationTime);
    }

    /// <summary>Las visitas del cliente con las fotos autorizadas, para retirarlas al eliminar su cuenta.</summary>
    public async Task<IReadOnlyList<ObjectId>> PermittedByClientAsync(string clientId, CancellationToken cancellationToken)
    {
        var found = await Visits
            .Find(Builders<BsonDocument>.Filter.Eq("clienteId", clientId) & Builders<BsonDocument>.Filter.Eq(_permissionField, true))
            .Project(Builders<BsonDocument>.Projection.Include("_id"))
            .ToListAsync(cancellationToken);
        return [.. found.Select(visit => visit["_id"].AsObjectId)];
    }

    /// <summary>Retira el permiso de una visita sin escribir evento: quien llama retira las fotos en el mismo paso.</summary>
    public Task WithdrawPermissionAsync(ObjectId visitId, DateTime nowUtc, CancellationToken cancellationToken) =>
        Visits.UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", visitId),
            Builders<BsonDocument>.Update.Set(_permissionField, false).Set(_updatedField, nowUtc),
            cancellationToken: cancellationToken);

    /// <summary>
    /// Guarda el permiso del cliente de publicar las fotos del trabajo. Si cambia, escribe <c>PermisoFotosCambiado</c> (quien publica o retira las fotos lo consume); repetir el
    /// mismo valor no cambia nada ni escribe evento.
    /// </summary>
    public Task<bool> SetPhotoPermissionAsync(VisitRecord visit, bool allowed, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visit);
        return MarketTransactions.RunAsync(database, async (transaction, token) =>
        {
            var filter = Builders<BsonDocument>.Filter;
            var changed = await Visits.UpdateOneAsync(
                transaction,
                filter.Eq("_id", visit.Id) & filter.Ne(_permissionField, allowed),
                Builders<BsonDocument>.Update.Set(_permissionField, allowed).Set(_updatedField, nowUtc),
                cancellationToken: token);
            if (changed.MatchedCount != 1)
            {
                return false;
            }

            var payload = VisitStore.Identifiers(visit);
            payload.Add("permiso", allowed);
            await outbox.AddAsync(transaction, OutboxMessage.Create(VisitCloseRules.PhotoPermissionEvent, $"{visit.Id}:{nowUtc.Ticks}", payload, nowUtc), token);
            return true;
        }, false, cancellationToken);
    }
}
