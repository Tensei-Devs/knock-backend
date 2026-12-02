using Knock.Market.Api.Common.Accounts;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Catalog.Data;

/// <summary>Lista de espera y oficios pedidos de una cuenta eliminada (spec 020, enmienda del 2026-11-29): se borran. No queda nada que disociar.</summary>
internal sealed class CatalogAccountEraser([FromKeyedServices(CatalogModuleExtensions.ModuleKey)] IMongoDatabase database) : IAccountEraser
{
    public async Task EraseAsync(string sub, CancellationToken cancellationToken)
    {
        var owner = Builders<BsonDocument>.Filter.Eq("usuarioId", sub);
        await database.GetCollection<BsonDocument>("listas_espera").DeleteManyAsync(owner, cancellationToken);
        await database.GetCollection<BsonDocument>("oficios_pedidos").DeleteManyAsync(owner, cancellationToken);
    }

    public async Task<bool> HasDataAsync(string sub, CancellationToken cancellationToken)
    {
        var owner = Builders<BsonDocument>.Filter.Eq("usuarioId", sub);
        return await database.GetCollection<BsonDocument>("listas_espera").Find(owner).Limit(1).AnyAsync(cancellationToken)
            || await database.GetCollection<BsonDocument>("oficios_pedidos").Find(owner).Limit(1).AnyAsync(cancellationToken);
    }

    public Task DissociateAsync(string sub, string pseudonym, CancellationToken cancellationToken) => Task.CompletedTask;
}
