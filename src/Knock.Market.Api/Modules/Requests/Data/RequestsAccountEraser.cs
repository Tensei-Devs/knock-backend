using Knock.Market.Api.Common.Accounts;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Requests.Data;

/// <summary>
/// Datos de una cuenta eliminada en las colecciones de Requests (spec 020, enmienda del 2026-11-29). Al borrar: la copia de sus bloqueos. Al disociar: su identificador en solicitudes,
/// cotizaciones, visitas, ajustes y envíos pasa al seudónimo y se vacía el texto libre que escribió. Cada escritura filtra por el identificador anterior, así que repetirla no cambia nada.
/// </summary>
internal sealed class RequestsAccountEraser([FromKeyedServices(RequestsModuleExtensions.ModuleKey)] IMongoDatabase database) : IAccountEraser
{
    private const string _clientField = "clienteId";
    private const string _technicianField = "tecnicoUsuarioId";
    private const string _cancelledByField = "cancelacion.por";

    private static readonly FilterDefinitionBuilder<BsonDocument> _filter = Builders<BsonDocument>.Filter;

    private static UpdateDefinitionBuilder<BsonDocument> Update => Builders<BsonDocument>.Update;

    public Task EraseAsync(string sub, CancellationToken cancellationToken) =>
        Collection(BlockProjectionStore.CollectionName).DeleteManyAsync(_filter.Eq("bloqueaId", sub) | _filter.Eq("bloqueadoId", sub), cancellationToken);

    public async Task<bool> HasDataAsync(string sub, CancellationToken cancellationToken) =>
        await Collection(BlockProjectionStore.CollectionName).Find(_filter.Eq("bloqueaId", sub) | _filter.Eq("bloqueadoId", sub)).Limit(1).AnyAsync(cancellationToken);

    public async Task DissociateAsync(string sub, string pseudonym, CancellationToken cancellationToken)
    {
        var asClient = _filter.Eq(_clientField, sub);
        var asTechnician = _filter.Eq(_technicianField, sub);

        // Primero el texto, que se localiza por el identificador anterior; el identificador cambia al final.
        await ClearAsync("solicitudes", asClient, "motivoCancelacion", cancellationToken);
        await ClearAsync("visitas", asClient, "reporteNoTerminado.texto", cancellationToken);
        await ClearAsync("visitas", asTechnician, "trabajo.descripcion", cancellationToken);
        await ClearAsync("visitas", asTechnician, "cotizacionFinal.descripcion", cancellationToken);
        await ClearAsync(
            "visitas",
            (asClient & _filter.Eq(_cancelledByField, "cliente")) | (asTechnician & _filter.Eq(_cancelledByField, "tecnico")),
            "cancelacion.motivo",
            cancellationToken);
        await ClearAsync("ajustes_precio", asTechnician, "motivo", cancellationToken);
        await Collection("visitas").UpdateManyAsync(asClient | asTechnician, Update.Unset("codigoCifrado"), cancellationToken: cancellationToken);
        await Collection("solicitudes").UpdateManyAsync(asClient, Update.Unset("elementoId"), cancellationToken: cancellationToken);

        foreach (var collection in new[] { "solicitudes", "visitas", "ajustes_precio" })
        {
            await ReplaceAsync(collection, _clientField, sub, pseudonym, cancellationToken);
        }

        foreach (var collection in new[] { "cotizaciones", "visitas", "ajustes_precio", "envios" })
        {
            await ReplaceAsync(collection, _technicianField, sub, pseudonym, cancellationToken);
        }
    }

    private async Task ClearAsync(string collection, FilterDefinition<BsonDocument> owner, string textField, CancellationToken cancellationToken) =>
        await Collection(collection).UpdateManyAsync(
            owner & _filter.Exists(textField), Update.Set(textField, string.Empty), cancellationToken: cancellationToken);

    private async Task ReplaceAsync(string collection, string field, string sub, string pseudonym, CancellationToken cancellationToken) =>
        await Collection(collection).UpdateManyAsync(_filter.Eq(field, sub), Update.Set(field, pseudonym), cancellationToken: cancellationToken);

    private IMongoCollection<BsonDocument> Collection(string name) => database.GetCollection<BsonDocument>(name);
}
