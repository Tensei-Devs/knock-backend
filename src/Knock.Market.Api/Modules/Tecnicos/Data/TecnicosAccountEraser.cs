using Knock.Market.Api.Common.Accounts;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Tecnicos.Data;

/// <summary>
/// Perfil de técnico de una cuenta eliminada (spec 020, enmienda del 2026-11-29). El perfil ya queda anonimizado por la spec 039; aquí se borran sus servicios y, al disociar, el
/// identificador de la persona pasa al seudónimo.
/// </summary>
internal sealed class TecnicosAccountEraser([FromKeyedServices(TecnicosModuleExtensions.ModuleKey)] IMongoDatabase database) : IAccountEraser
{
    private const string _servicesCollection = "servicios_tecnico";

    private static readonly FilterDefinitionBuilder<BsonDocument> _filter = Builders<BsonDocument>.Filter;

    private IMongoCollection<BsonDocument> Technicians => database.GetCollection<BsonDocument>(TechnicianProfileStore.CollectionName);

    public async Task EraseAsync(string sub, CancellationToken cancellationToken)
    {
        var technician = await Technicians.Find(_filter.Eq("usuarioId", sub))
            .Project(Builders<BsonDocument>.Projection.Include("_id")).FirstOrDefaultAsync(cancellationToken);
        if (technician is not null)
        {
            await database.GetCollection<BsonDocument>(_servicesCollection).DeleteManyAsync(_filter.Eq("tecnicoId", technician["_id"]), cancellationToken);
        }
    }

    public Task DissociateAsync(string sub, string pseudonym, CancellationToken cancellationToken) =>
        Technicians.UpdateManyAsync(
            _filter.Eq("usuarioId", sub), Builders<BsonDocument>.Update.Set("usuarioId", pseudonym), cancellationToken: cancellationToken);
}
