using Knock.Messaging.Api.Modules.Avisos.Push;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Messaging.Api.Modules.Avisos.Data;

/// <summary>
/// Borra y verifica lo que Mensajería guarda de una persona eliminada en este módulo (spec 037, PRE-03): dispositivos (<c>notifications.dispositivos</c>), avisos y preferencias. Cada colección se filtra
/// solo por el identificador de la persona; no toca los avisos de nadie más.
/// </summary>
internal sealed class AvisosDePersonaStore(IMongoDatabase database) : IAvisosApi
{
    private readonly (IMongoCollection<BsonDocument> Collection, string Field)[] _collections =
    [
        (database.GetCollection<BsonDocument>("notifications.dispositivos"), "personaId"),
        (database.GetCollection<BsonDocument>(AvisosEnAppStore.CollectionName), "usuarioId"),
        (database.GetCollection<BsonDocument>(PreferenciasDeAvisosStore.CollectionName), "usuarioId"),
    ];

    public async Task ErasePersonAsync(string person, CancellationToken cancellationToken)
    {
        foreach (var (collection, field) in _collections)
        {
            await collection.DeleteManyAsync(Builders<BsonDocument>.Filter.Eq(field, person), cancellationToken);
        }
    }

    public async Task<bool> HasPersonDataAsync(string person, CancellationToken cancellationToken)
    {
        foreach (var (collection, field) in _collections)
        {
            if (await collection.Find(Builders<BsonDocument>.Filter.Eq(field, person)).Limit(1).AnyAsync(cancellationToken))
            {
                return true;
            }
        }

        return false;
    }
}
