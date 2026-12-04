using System.Security.Cryptography;
using System.Text;
using Knock.Hosting.Data;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Tecnicos.Dtos;
using Knock.Market.Api.Modules.Tecnicos.Services;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Tecnicos.Data;

/// <summary>
/// Colección <c>fotos_trabajos</c> (spec 046, TEC-07): una foto por documento <c>{ tecnicoId, visitaId, url, permiso, moderada, creadoEn }</c>. Quien publica o retira
/// las fotos (spec 050, VIS-11, con la moderación de la 031) escribe aquí; esta lectura solo devuelve las que tienen <c>permiso</c> y <c>moderada</c> verdaderos, de la
/// más reciente a la más antigua (el <c>_id</c> crece con el tiempo y es el cursor).
/// </summary>
internal sealed class WorkPhotoStore(
    [FromKeyedServices(TecnicosModuleExtensions.ModuleKey)] IMongoDatabase database,
    IOptions<KnockMongoOptions> options) : IWorkPhotoReader
{
    public const string CollectionName = "fotos_trabajos";

    public async Task<IReadOnlyList<WorkPhotoResponse>> ListAsync(ObjectId technicianId, ObjectId? after, int limit, CancellationToken cancellationToken)
    {
        var filters = Builders<BsonDocument>.Filter;
        var filter = filters.Eq("tecnicoId", technicianId) & filters.Eq("permiso", true) & filters.Eq("moderada", true);
        if (after is { } cursor)
        {
            filter &= filters.Lt("_id", cursor);
        }

        var documents = await database.GetCollection<BsonDocument>(CollectionName).Find(filter, new FindOptions { MaxTime = options.Value.QueryMaxTime })
            .Project(Builders<BsonDocument>.Projection.Include("url").Include("creadoEn").Include("titulo")).Sort(Builders<BsonDocument>.Sort.Descending("_id"))
            .Limit(limit + 1).ToListAsync(cancellationToken);
        return [.. documents.Where(d => d.GetValue("url", BsonNull.Value).IsString).Select(ToPhoto)];
    }

    internal static WorkPhotoResponse ToPhoto(BsonDocument d) => new(
        d["_id"].AsObjectId.ToString(),
        d["url"].AsString,
        d.GetValue("creadoEn", BsonNull.Value) is { IsValidDateTime: true } created ? created.ToUniversalTime() : d["_id"].AsObjectId.CreationTime,
        d.GetValue("titulo", BsonNull.Value) is { IsString: true } title ? title.AsString : null);

    /// <summary>
    /// Guarda una foto publicada. El <c>_id</c> sale de la fecha del trabajo y de una huella de la visita y la dirección: dos entregas simultáneas escriben el mismo documento y no la
    /// duplican, y el orden por <c>_id</c> sigue siendo del trabajo más reciente al más antiguo.
    /// </summary>
    public async Task SaveAsync(ObjectId technicianId, ObjectId visitId, string url, string? title, DateTime finishedAtUtc, CancellationToken cancellationToken)
    {
        var id = IdFor(visitId, url, finishedAtUtc);
        var document = new BsonDocument
        {
            { "_id", id },
            { "tecnicoId", technicianId },
            { "visitaId", visitId },
            { "url", url },
            { "permiso", true },
            { "moderada", true },
            { "creadoEn", finishedAtUtc },
        };
        if (title is not null)
        {
            document.Add("titulo", title);
        }

        try
        {
            await Photos.ReplaceOneAsync(Builders<BsonDocument>.Filter.Eq("_id", id), document, new ReplaceOptions { IsUpsert = true }, cancellationToken);
        }
        catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // Otra entrega la insertó al mismo tiempo con el mismo contenido.
        }
    }

    /// <summary>Deja de mostrar las fotos que cumplen el filtro y devuelve sus direcciones.</summary>
    public async Task<IReadOnlyList<string>> HideAsync(string field, ObjectId value, CancellationToken cancellationToken)
    {
        var filter = Builders<BsonDocument>.Filter.Eq(field, value);
        await Photos.UpdateManyAsync(filter, Builders<BsonDocument>.Update.Set("permiso", false), cancellationToken: cancellationToken);
        var documents = await Photos.Find(filter).Project(Builders<BsonDocument>.Projection.Include("url")).ToListAsync(cancellationToken);
        return [.. documents.Where(d => d.GetValue("url", BsonNull.Value).IsString).Select(d => d["url"].AsString)];
    }

    public Task DeleteAsync(string field, ObjectId value, CancellationToken cancellationToken) =>
        Photos.DeleteManyAsync(Builders<BsonDocument>.Filter.Eq(field, value), cancellationToken);

    private IMongoCollection<BsonDocument> Photos => database.GetCollection<BsonDocument>(CollectionName);

    private static ObjectId IdFor(ObjectId visitId, string url, DateTime finishedAtUtc)
    {
        var bytes = new byte[12];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)new DateTimeOffset(DateTime.SpecifyKind(finishedAtUtc, DateTimeKind.Utc)).ToUnixTimeSeconds());
        SHA256.HashData(Encoding.UTF8.GetBytes($"{visitId}|{url}")).AsSpan(0, 8).CopyTo(bytes.AsSpan(4));
        return new ObjectId(bytes);
    }
}
