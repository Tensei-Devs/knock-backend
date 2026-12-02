using Knock.Market.Api.Common.Bandeja;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Requests.Data;

internal static class InsercionUnica
{
    /// <summary>Escribe el mensaje una sola vez: si ya existe el mismo <c>_id</c> no hace nada (reintentar la operación no duplica) y cuenta el evento si es <c>sin_destino</c>.</summary>
    public static async Task InsertarUnaVezAsync(IMongoCollection<BsonDocument> outbox, BsonDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        ArgumentNullException.ThrowIfNull(document);
        try
        {
            await outbox.InsertOneAsync(document, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // Ya estaba escrito: su _id es determinista.
        }

        DocumentoDeBandeja.Escrito(document["tipo"].AsString);
    }
}
