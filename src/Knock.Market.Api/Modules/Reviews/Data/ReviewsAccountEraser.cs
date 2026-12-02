using Knock.Market.Api.Common.Accounts;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Reviews.Data;

/// <summary>
/// Opiniones de una cuenta eliminada (spec 051, enmienda del 2026-11-29). Al borrar: las fotos de las opiniones que escribió y las respuestas que dio como técnico. Al disociar: su
/// identificador pasa al seudónimo y se quita el comentario; las estrellas siguen contando.
/// </summary>
internal sealed class ReviewsAccountEraser([FromKeyedServices(ReviewsModuleExtensions.ModuleKey)] IMongoDatabase database) : IAccountEraser
{
    private static readonly FilterDefinitionBuilder<BsonDocument> _filter = Builders<BsonDocument>.Filter;

    private IMongoCollection<BsonDocument> Reviews => database.GetCollection<BsonDocument>(ReviewStore.CollectionName);

    public async Task EraseAsync(string sub, CancellationToken cancellationToken)
    {
        await Reviews.UpdateManyAsync(
            _filter.Eq("clienteId", sub), Builders<BsonDocument>.Update.Set("fotos", new BsonArray()), cancellationToken: cancellationToken);
        var technician = await database.GetCollection<BsonDocument>("tecnicos").Find(_filter.Eq("usuarioId", sub))
            .Project(Builders<BsonDocument>.Projection.Include("_id")).FirstOrDefaultAsync(cancellationToken);
        if (technician is not null)
        {
            await Reviews.UpdateManyAsync(
                _filter.Eq("tecnicoId", technician["_id"]), Builders<BsonDocument>.Update.Unset("respuesta"), cancellationToken: cancellationToken);
        }
    }

    public async Task<bool> HasDataAsync(string sub, CancellationToken cancellationToken)
    {
        if (await Reviews.Find(_filter.Eq("clienteId", sub) & _filter.SizeGt("fotos", 0)).Limit(1).AnyAsync(cancellationToken))
        {
            return true;
        }

        var technician = await database.GetCollection<BsonDocument>("tecnicos").Find(_filter.Eq("usuarioId", sub))
            .Project(Builders<BsonDocument>.Projection.Include("_id")).FirstOrDefaultAsync(cancellationToken);
        return technician is not null && await Reviews.Find(_filter.Eq("tecnicoId", technician["_id"]) & _filter.Exists("respuesta")).Limit(1).AnyAsync(cancellationToken);
    }

    public Task DissociateAsync(string sub, string pseudonym, CancellationToken cancellationToken) =>
        Reviews.UpdateManyAsync(
            _filter.Eq("clienteId", sub),
            Builders<BsonDocument>.Update.Set("clienteId", pseudonym).Set("anonimizada", true).Unset("comentario"),
            cancellationToken: cancellationToken);
}
