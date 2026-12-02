using Knock.Market.Api.Common.Accounts;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Assistant.Data;

/// <summary>Registro de uso de IA y bitácoras de una cuenta eliminada (spec 024, enmienda del 2026-11-29): se borran. No queda nada que disociar.</summary>
internal sealed class AssistantAccountEraser(IMongoDatabase database) : IAccountEraser
{
    public async Task EraseAsync(string sub, CancellationToken cancellationToken)
    {
        await database.GetCollection<BsonDocument>(UsoIaStore.CollectionName).DeleteManyAsync(Builders<BsonDocument>.Filter.Eq("usuarioId", sub), cancellationToken);
        await database.GetCollection<BsonDocument>(BitacoraStore.CollectionName).DeleteManyAsync(Builders<BsonDocument>.Filter.Eq("tecnicoId", sub), cancellationToken);
    }

    public async Task<bool> HasDataAsync(string sub, CancellationToken cancellationToken) =>
        await database.GetCollection<BsonDocument>(UsoIaStore.CollectionName).Find(Builders<BsonDocument>.Filter.Eq("usuarioId", sub)).Limit(1).AnyAsync(cancellationToken)
        || await database.GetCollection<BsonDocument>(BitacoraStore.CollectionName).Find(Builders<BsonDocument>.Filter.Eq("tecnicoId", sub)).Limit(1).AnyAsync(cancellationToken);

    public Task DissociateAsync(string sub, string pseudonym, CancellationToken cancellationToken) => Task.CompletedTask;
}
