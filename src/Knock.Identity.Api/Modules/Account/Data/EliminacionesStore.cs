using Knock.Identity.Api.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Identity.Api.Modules.Account.Data;

/// <summary>Los servicios que deben confirmar que borraron los datos de una persona eliminada (spec 039, ELI-02).</summary>
internal static class ServiciosDeEliminacion
{
    public const string Identity = "identidad";
    public const string Market = "mercado";
    public const string Messaging = "mensajeria";

    public static readonly IReadOnlyList<string> All = [Identity, Market, Messaging];
}

/// <summary>Estado de un servicio en una eliminación: si confirmó, cuántos envíos del evento lleva y cuándo fue el último (spec 039, ELI-02).</summary>
internal sealed record ServicioDeEliminacion(bool Confirmed, int Attempts, DateTime? LastAttemptAt);

/// <summary>Una eliminación en curso o terminada: solo el <c>sub</c>, fechas y el estado de cada servicio; nunca datos de la persona.</summary>
internal sealed record EliminacionDeCuenta(string Sub, DateTime StartedAt, bool ErrorLogged, IReadOnlyDictionary<string, ServicioDeEliminacion> Services)
{
    public bool AllConfirmed => ServiciosDeEliminacion.All.All(service => Services.TryGetValue(service, out var state) && state.Confirmed);
}

/// <summary>Colección <c>eliminaciones</c> (spec 039, ELI-02): el registro de la eliminación con el estado de cada servicio.</summary>
internal interface IEliminacionesStore
{
    /// <summary>Abre el registro (idempotente): los tres servicios <c>pendiente</c>; Mercado y Mensajería con un envío ya contado en <paramref name="now"/>.</summary>
    Task StartAsync(string sub, DateTime now, CancellationToken cancellationToken);

    Task<IReadOnlyList<EliminacionDeCuenta>> ListInProgressAsync(int limit, CancellationToken cancellationToken);

    Task ConfirmAsync(string sub, string service, DateTime now, CancellationToken cancellationToken);

    /// <summary>Cuenta un envío más del evento al servicio.</summary>
    Task RecordAttemptAsync(string sub, string service, DateTime now, CancellationToken cancellationToken);

    /// <summary>Marca que ya se dejó el registro <c>Error</c> de las 24 horas, para no repetirlo en cada corrida.</summary>
    Task MarkErrorLoggedAsync(string sub, CancellationToken cancellationToken);

    /// <summary>Cierra el registro: la eliminación quedó completa.</summary>
    Task CompleteAsync(string sub, DateTime now, CancellationToken cancellationToken);

    /// <summary>Borra un registro que ya no corresponde a una eliminación (la cuenta no llegó a eliminarse).</summary>
    Task DiscardAsync(string sub, CancellationToken cancellationToken);
}

internal sealed class EliminacionesStore([FromKeyedServices(DataExtensions.DatabaseKey)] IMongoDatabase database) : IEliminacionesStore
{
    public const string CollectionName = "eliminaciones";
    private const string _inProgress = "eliminando";
    private const string _done = "eliminada";
    private const string _services = "servicios";

    private static readonly FilterDefinitionBuilder<BsonDocument> _filter = Builders<BsonDocument>.Filter;

    private IMongoCollection<BsonDocument> Records => database.GetCollection<BsonDocument>(CollectionName);

    public Task StartAsync(string sub, DateTime now, CancellationToken cancellationToken)
    {
        var services = new BsonDocument();
        foreach (var service in ServiciosDeEliminacion.All)
        {
            var sent = service != ServiciosDeEliminacion.Identity;
            services[service] = new BsonDocument { ["estado"] = "pendiente", ["intentos"] = sent ? 1 : 0, ["ultimoIntento"] = sent ? now : BsonNull.Value };
        }

        return Records.UpdateOneAsync(
            _filter.Eq("_id", sub),
            Builders<BsonDocument>.Update.SetOnInsert("estado", _inProgress).SetOnInsert("iniciadaEn", now).SetOnInsert(_services, services),
            new UpdateOptions { IsUpsert = true },
            cancellationToken);
    }

    public async Task<IReadOnlyList<EliminacionDeCuenta>> ListInProgressAsync(int limit, CancellationToken cancellationToken)
    {
        var found = await Records.Find(_filter.Eq("estado", _inProgress)).SortBy(x => x["iniciadaEn"]).Limit(limit).ToListAsync(cancellationToken);
        return [.. found.Select(Read)];
    }

    public Task ConfirmAsync(string sub, string service, DateTime now, CancellationToken cancellationToken) =>
        Records.UpdateOneAsync(_filter.Eq("_id", sub), Builders<BsonDocument>.Update.Set($"{_services}.{service}.estado", "confirmado").Set($"{_services}.{service}.confirmadoEn", now), cancellationToken: cancellationToken);

    public Task RecordAttemptAsync(string sub, string service, DateTime now, CancellationToken cancellationToken) =>
        Records.UpdateOneAsync(_filter.Eq("_id", sub), Builders<BsonDocument>.Update.Inc($"{_services}.{service}.intentos", 1).Set($"{_services}.{service}.ultimoIntento", now), cancellationToken: cancellationToken);

    public Task MarkErrorLoggedAsync(string sub, CancellationToken cancellationToken) =>
        Records.UpdateOneAsync(_filter.Eq("_id", sub), Builders<BsonDocument>.Update.Set("errorRegistrado", true), cancellationToken: cancellationToken);

    public Task CompleteAsync(string sub, DateTime now, CancellationToken cancellationToken) =>
        Records.UpdateOneAsync(_filter.Eq("_id", sub), Builders<BsonDocument>.Update.Set("estado", _done).Set("terminadaEn", now), cancellationToken: cancellationToken);

    public Task DiscardAsync(string sub, CancellationToken cancellationToken) =>
        Records.DeleteOneAsync(_filter.Eq("_id", sub) & _filter.Eq("estado", _inProgress), cancellationToken);

    private static EliminacionDeCuenta Read(BsonDocument document)
    {
        var services = new Dictionary<string, ServicioDeEliminacion>(StringComparer.Ordinal);
        foreach (var service in ServiciosDeEliminacion.All)
        {
            var state = document[_services].AsBsonDocument.GetValue(service, new BsonDocument()).AsBsonDocument;
            services[service] = new ServicioDeEliminacion(
                state.GetValue("estado", "pendiente").AsString == "confirmado",
                state.GetValue("intentos", 0).ToInt32(),
                state.TryGetValue("ultimoIntento", out var last) && last.IsValidDateTime ? last.ToUniversalTime() : null);
        }

        return new EliminacionDeCuenta(document["_id"].AsString, document["iniciadaEn"].ToUniversalTime(), document.GetValue("errorRegistrado", false).ToBoolean(), services);
    }
}
