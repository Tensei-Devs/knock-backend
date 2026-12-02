using Knock.Hosting.Data;
using Knock.Identity.Api.Hosting;
using Knock.Identity.Api.Modules.Panel;
using Knock.Identity.Api.Modules.Safety.Domain;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Identity.Api.Modules.Safety.Data;

/// <summary>
/// La apelación de una persona suspendida sobre la colección <c>reportes</c> (spec 060, §6): <c>apelacion.origen</c> y <c>apelacion.resuelta</c>. Las escrituras son operaciones condicionadas al estado
/// leído, así que de dos apelaciones o de dos resoluciones simultáneas gana una. El texto nunca sale de aquí hacia un registro.
/// </summary>
internal sealed class SuspensionAppealStore(
    [FromKeyedServices(DataExtensions.DatabaseKey)] IMongoDatabase database,
    IOptions<KnockMongoOptions> mongoOptions)
{
    private const string _idField = "_id";
    private const string _stateField = "estado";
    private const string _reportedField = "reportadoId";
    private const string _appealField = "apelacion";
    private const string _originField = "apelacion.origen";
    private const string _resolvedField = "apelacion.resuelta";
    private const string _resolvedDecisionField = "apelacion.resuelta.decision";
    private const string _presentedField = "apelacion.creadoEn";

    private static readonly FilterDefinitionBuilder<BsonDocument> _filter = Builders<BsonDocument>.Filter;

    private IMongoCollection<BsonDocument> Reports => database.GetCollection<BsonDocument>(ReportesStore.ReportsCollection);

    public async Task<ReportForAppeal?> FindAsync(ObjectId id, CancellationToken cancellationToken)
    {
        var document = await Reports.Find(_filter.Eq(_idField, id), new FindOptions { MaxTime = mongoOptions.Value.QueryMaxTime }).Limit(1).FirstOrDefaultAsync(cancellationToken);
        if (document is null || !document.TryGetValue(_reportedField, out var reported) || !reported.IsString)
        {
            return null;
        }

        return new ReportForAppeal(
            reported.AsString,
            document[_stateField].AsString,
            document.TryGetValue("decision", out var decision) && decision is BsonDocument stored && stored.TryGetValue("decididoPor", out var by) && by.IsString ? by.AsString : null,
            document.TryGetValue(_appealField, out var appeal) && appeal is BsonDocument appealDocument ? ToAppeal(appealDocument) : null);
    }

    /// <summary>Guarda la apelación de la suspensión en una operación condicionada a que el reporte esté decidido, sea de esa persona y no tenga apelación. Falso si no se aplicó.</summary>
    public async Task<bool> OpenAsync(ObjectId id, string reportedId, string text, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var result = await Reports.UpdateOneAsync(
            _filter.Eq(_idField, id) & _filter.Eq(_reportedField, reportedId) & _filter.Eq(_stateField, ReportStates.Decided) & _filter.Exists("decision") & _filter.Exists(_appealField, exists: false),
            Builders<BsonDocument>.Update
                .Set(_appealField, new BsonDocument { ["texto"] = text, ["creadoEn"] = new BsonDateTime(nowUtc), ["origen"] = AppealOrigins.Suspension })
                .Set(_stateField, ReportStates.Appealed),
            cancellationToken: cancellationToken);
        return result.ModifiedCount > 0;
    }

    /// <summary>
    /// Cierra la apelación de la suspensión dentro de la transacción de quien llama: el reporte vuelve a <c>decidido</c> y <c>apelacion.resuelta</c> guarda la decisión, quién resolvió y la marca «misma persona».
    /// Falso si ya estaba resuelta o dejó de ser una apelación de suspensión.
    /// </summary>
    public async Task<bool> ResolveAsync(StoreTransaction transaction, ObjectId id, string decision, string by, bool samePerson, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var result = await Reports.UpdateOneAsync(
            (IClientSessionHandle)transaction.Handle,
            _filter.Eq(_idField, id) & _filter.Eq(_stateField, ReportStates.Appealed) & _filter.Eq(_originField, AppealOrigins.Suspension) & _filter.Exists(_resolvedField, exists: false),
            Builders<BsonDocument>.Update
                .Set(_stateField, ReportStates.Decided)
                .Set(_resolvedField, new BsonDocument { ["decision"] = decision, ["en"] = new BsonDateTime(nowUtc), ["por"] = by, ["mismaPersona"] = samePerson }),
            cancellationToken: cancellationToken);
        return result.ModifiedCount == 1;
    }

    /// <summary>
    /// Las apelaciones de suspensión de un estado (<c>pendiente</c>, <c>aceptada</c> o <c>rechazada</c>) por antigüedad de la apelación y luego por <c>_id</c>, con cursor (spec 060, APE-01). Pide <paramref name="take"/>
    /// elementos. Solo lee identificador, fechas, gravedad y la marca «misma persona»: el texto no sale de aquí.
    /// </summary>
    public async Task<IReadOnlyList<QueuedAppeal>> ListAsync(string state, AppealQueueCursor? after, int take, CancellationToken cancellationToken)
    {
        var condition = _filter.Eq(_originField, AppealOrigins.Suspension);
        condition &= state switch
        {
            AppealStates.Accepted => _filter.Eq(_resolvedDecisionField, AppealDecisions.Accept),
            AppealStates.Rejected => _filter.Eq(_resolvedDecisionField, AppealDecisions.Reject),
            _ => _filter.Exists(_resolvedField, exists: false),
        };
        if (after is { } cursor)
        {
            var at = new BsonDateTime(cursor.At);
            condition &= _filter.Gt(_presentedField, at) | (_filter.Eq(_presentedField, at) & _filter.Gt(_idField, cursor.Id));
        }

        var documents = await Reports.Find(condition, new FindOptions { MaxTime = mongoOptions.Value.QueryMaxTime })
            .Sort(Builders<BsonDocument>.Sort.Ascending(_presentedField).Ascending(_idField))
            .Limit(take)
            .Project(Builders<BsonDocument>.Projection.Include("gravedad").Include(_appealField + ".creadoEn").Include(_resolvedField))
            .ToListAsync(cancellationToken);
        return [.. documents.Select(ToQueued)];
    }

    private static QueuedAppeal ToQueued(BsonDocument d)
    {
        var appeal = d.TryGetValue(_appealField, out var a) && a is BsonDocument document ? document : new BsonDocument();
        var resolved = appeal.TryGetValue("resuelta", out var r) && r is BsonDocument resolution ? resolution : null;
        return new QueuedAppeal(
            d[_idField].AsObjectId,
            resolved is not null && resolved.TryGetValue("decision", out var decision) && decision.IsString ? decision.AsString : string.Empty,
            appeal.TryGetValue("creadoEn", out var created) && created.IsValidDateTime ? created.ToUniversalTime() : DateTime.MinValue,
            resolved is not null && resolved.TryGetValue("en", out var at) && at.IsValidDateTime ? at.ToUniversalTime() : null,
            d.TryGetValue("gravedad", out var severity) && severity.IsString ? severity.AsString : null,
            resolved is not null && resolved.TryGetValue("mismaPersona", out var same) && same.IsBoolean && same.AsBoolean);
    }

    private static StoredAppeal ToAppeal(BsonDocument appeal)
    {
        var resolved = appeal.TryGetValue("resuelta", out var value) && value is BsonDocument document ? document : null;
        return new StoredAppeal(
            appeal.TryGetValue("texto", out var text) && text.IsString ? text.AsString : string.Empty,
            appeal.TryGetValue("creadoEn", out var created) && created.IsValidDateTime ? created.ToUniversalTime() : DateTime.MinValue,
            appeal.TryGetValue("origen", out var origin) && origin.IsString ? origin.AsString : AppealOrigins.Session,
            resolved is not null && resolved.TryGetValue("decision", out var decision) && decision.IsString ? decision.AsString : null,
            resolved is not null && resolved.TryGetValue("en", out var at) && at.IsValidDateTime ? at.ToUniversalTime() : null);
    }
}
