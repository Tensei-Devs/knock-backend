using Knock.Market.Api.Modules.Tecnicos.Domain;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Tecnicos.Data;

/// <summary>Perfil del técnico y sus fotos de trabajos para la cuenta de la persona (spec 039, R-22 y R-25). Cada consulta se filtra por el identificador de la persona del token de servicio.</summary>
internal sealed class TechnicianAccountStore([FromKeyedServices(TecnicosModuleExtensions.ModuleKey)] IMongoDatabase database)
{
    public const string RemovedOwnerPrefix = "perfil-eliminado-";

    private static readonly string[] _profileFields = ["nombre", "nombreNegocio", "descripcion", "oficios", "anios", "estado", "creadoEn"];

    private IMongoCollection<BsonDocument> Technicians => database.GetCollection<BsonDocument>(TechnicianProfileStore.CollectionName);

    public async Task<string?> ExportProfileJsonAsync(string sub, CancellationToken cancellationToken)
    {
        var profile = await Technicians.Find(Builders<BsonDocument>.Filter.Eq("usuarioId", sub)).FirstOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            return null;
        }

        var picked = new BsonDocument();
        foreach (var name in _profileFields.Where(profile.Contains))
        {
            picked[name] = profile[name];
        }

        return picked.ToJson(new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson });
    }

    /// <summary>Si el perfil de técnico de la persona todavía no está anonimizado o conserva fotos de trabajos (verificación de la eliminación, spec 039, ELI-02).</summary>
    public async Task<bool> HasPersonalDataAsync(string sub, CancellationToken cancellationToken)
    {
        var f = Builders<BsonDocument>.Filter;
        var profile = await Technicians.Find(f.Eq("usuarioId", sub)).Project(Builders<BsonDocument>.Projection.Include("_id").Include("estado")).FirstOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            return false;
        }

        return profile.GetValue("estado", string.Empty).AsString != "eliminado"
            || await database.GetCollection<BsonDocument>(WorkPhotoStore.CollectionName).Find(f.Eq("tecnicoId", profile["_id"])).Limit(1).AnyAsync(cancellationToken);
    }

    /// <summary>El identificador del perfil de técnico de la persona, o <see langword="null"/> si no tiene.</summary>
    public async Task<string?> FindProfileIdAsync(string sub, CancellationToken cancellationToken)
    {
        var profile = await Technicians.Find(Builders<BsonDocument>.Filter.Eq("usuarioId", sub)).Project(Builders<BsonDocument>.Projection.Include("_id")).FirstOrDefaultAsync(cancellationToken);
        return profile?["_id"].AsObjectId.ToString();
    }

    /// <summary>
    /// Quita el perfil profesional de una persona que conserva su cuenta (spec 046, PRO-D01): lo anonimiza, borra sus horarios, servicios con precio y fotos de trabajo y suelta el <c>usuarioId</c> del perfil para que la persona pueda
    /// registrarse de nuevo con un perfil nuevo (PRO-D02). El identificador del perfil se conserva para no romper el historial de quien lo contrató. Repetirlo no cambia nada.
    /// </summary>
    public async Task RemoveProfileAsync(string sub, CancellationToken cancellationToken)
    {
        if (await FindProfileIdAsync(sub, cancellationToken) is not { } id)
        {
            return;
        }

        await AnonymizeProfileAsync(sub, cancellationToken);
        var objectId = ObjectId.Parse(id);
        await database.GetCollection<BsonDocument>(TecnicosAccountEraser.ServicesCollection).DeleteManyAsync(Builders<BsonDocument>.Filter.Eq("tecnicoId", objectId), cancellationToken);
        await Technicians.UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", objectId),
            Builders<BsonDocument>.Update.Set("usuarioId", RemovedOwnerPrefix + id),
            cancellationToken: cancellationToken);
    }

    public async Task AnonymizeProfileAsync(string sub, CancellationToken cancellationToken)
    {
        var f = Builders<BsonDocument>.Filter;
        var profile = await Technicians.Find(f.Eq("usuarioId", sub)).Project(Builders<BsonDocument>.Projection.Include("_id")).FirstOrDefaultAsync(cancellationToken);
        if (profile is null)
        {
            return;
        }

        await Technicians.UpdateOneAsync(
            f.Eq("_id", profile["_id"]),
            Builders<BsonDocument>.Update.Set("estado", "eliminado").Set("oculto", true).Set("nombre", "Técnico eliminado")
                .Unset("nombreNegocio").Unset("descripcion").Unset("fotoUrl").Unset("tallerDireccion").Unset("ubicacionBase").Unset("otroOficio")
                .Unset(TechnicianSearchFields.PublicName).Unset(TechnicianSearchFields.Words).Unset("horarios"),
            cancellationToken: cancellationToken);
        await database.GetCollection<BsonDocument>(WorkPhotoStore.CollectionName).DeleteManyAsync(f.Eq("tecnicoId", profile["_id"]), cancellationToken);
    }
}
