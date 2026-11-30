using Knock.Hosting.Concurrency;
using Knock.Hosting.Data;
using Knock.Market.Api.Common.Bandeja;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Tecnicos.Domain;
using Knock.Market.Api.Modules.Tecnicos.Services;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Tecnicos.Data;

/// <summary>
/// Perfiles de la colección <c>tecnicos</c> (spec 046, §6). Usa los nombres de campo que ya leen la elegibilidad de cotizar (<c>coloniaBaseId</c>,
/// <c>ubicacionBase</c>, <c>radioAtencionKm</c>, <c>estado</c>, <c>oculto</c>) y la elección de cotización (<c>tallerDireccion</c>, <c>nivelVerificacion</c>).
/// </summary>
internal sealed class TechnicianProfileStore(
    [FromKeyedServices(TecnicosModuleExtensions.ModuleKey)] IMongoDatabase database,
    IOptions<KnockMongoOptions> options) : ITechnicianProfileStore, ITechnicianProfileReader
{
    public const string CollectionName = "tecnicos";

    private IMongoCollection<BsonDocument> Technicians => database.GetCollection<BsonDocument>(CollectionName);

    public async Task<bool> ExistsAsync(string sub, CancellationToken cancellationToken) =>
        await Technicians.Find(Builders<BsonDocument>.Filter.Eq("usuarioId", sub), new FindOptions { MaxTime = options.Value.QueryMaxTime })
            .Project(Builders<BsonDocument>.Projection.Include("_id")).FirstOrDefaultAsync(cancellationToken) is not null;

    public Task<bool> InsertAsync(NewTechnician technician, CancellationToken cancellationToken) =>
        InsertSerializedAsync(
            technician.Sub,
            () => ExistsAsync(technician.Sub, cancellationToken),
            () => InsertOnceAsync(
                () => Technicians.InsertOneAsync(ToDocument(technician), cancellationToken: cancellationToken),
                () => ExistsAsync(technician.Sub, cancellationToken),
                delay => Task.Delay(delay, cancellationToken)),
            cancellationToken);

    public const string OutboxCollection = "outbox";
    public const string RegisteredEvent = "TecnicoRegistrado";

    public async Task EnsureRegisteredEventAsync(string sub, DateTime atUtc, CancellationToken cancellationToken)
    {
        try
        {
            await database.GetCollection<BsonDocument>(OutboxCollection).InsertOneAsync(ToRegisteredEvent(sub, atUtc), cancellationToken: cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // El aviso de esta cuenta ya estaba escrito: su _id es determinista.
        }

        DocumentoDeBandeja.Escrito(RegisteredEvent);
    }

    /// <summary>El aviso a Identidad: solo el <c>sub</c>, con <c>_id</c> <c>TecnicoRegistrado:{sub}</c>.</summary>
    internal static BsonDocument ToRegisteredEvent(string sub, DateTime atUtc) =>
        DocumentoDeBandeja.Nuevo($"{RegisteredEvent}:{sub}", RegisteredEvent, sub, new BsonDocument { { "usuarioId", sub } }, atUtc);

    /// <summary>
    /// Causa raíz de CA-69 intermitente: varios <c>insert</c> a la vez sobre la misma llave única pueden bloquearse entre sí en documentdb-local («Could not acquire lock ... due to deadlock»)
    /// y agotar los reintentos mientras todos esperan el candado del otro, lo que daba 500. Dentro de la instancia, los registros de una misma cuenta se turnan (candado por franja de <c>sub</c>)
    /// y quien entra después relee el perfil: si ya existe responde «ya existía» sin escribir. Entre instancias sigue valiendo la llave única más la relectura y el reintento de <see cref="InsertOnceAsync"/>.
    /// </summary>
    internal static Task<bool> InsertSerializedAsync(string sub, Func<Task<bool>> exists, Func<Task<bool>> insert, CancellationToken cancellationToken) =>
        KeyedGate.RunAsync(sub, async () => !await exists() && await insert(), cancellationToken);

    /// <summary>
    /// Dos registros simultáneos de la misma cuenta chocan en el índice único de <c>usuarioId</c>: MongoDB responde «llave duplicada» (11000) y DocumentDB puede responder «conflicto
    /// de escritura» (112) o «interbloqueo» (24). Ante cualquier error del servidor se relee el perfil por <c>usuarioId</c>: si existe, el otro registro ganó (CA-69, <see langword="false"/>); si no, los conflictos se reintentan con espera
    /// creciente y, agotados los intentos (u otro error), se relanza la excepción.
    /// </summary>
    internal static async Task<bool> InsertOnceAsync(Func<Task> insert, Func<Task<bool>> exists, Func<TimeSpan, Task> wait)
    {
        var attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                await insert();
                return true;
            }
            catch (MongoException exception)
            {
                // Cualquier fallo del servidor con el perfil ya guardado significa que el otro registro ganó (CA-69): no es un 500.
                if (await exists())
                {
                    return false;
                }

                if (!IsConflict(exception) || attempt >= _maxWriteConflictAttempts)
                {
                    throw;
                }

                await wait(TimeSpan.FromMilliseconds(_backoffMilliseconds * attempt));
            }
        }
    }

    private static bool IsConflict(MongoException exception) =>
        exception is MongoWriteException { WriteError.Category: ServerErrorCategory.DuplicateKey }
        or MongoWriteException { WriteError.Code: _writeConflictCode }
        or MongoCommandException { Code: _duplicateKeyCode or _writeConflictCode }
        || IsDeadlock(exception);

    private static bool IsDeadlock(Exception exception) =>
        exception is MongoCommandException { Code: _lockErrorCode } command && command.Message.Contains("deadlock", StringComparison.OrdinalIgnoreCase);

    private const int _duplicateKeyCode = 11000;

    private const int _writeConflictCode = 112;

    /// <summary>Código 24 de documentdb-local («Could not acquire lock ... due to deadlock»): la escritura no se aplicó. Solo cuenta si el mensaje dice «deadlock».</summary>
    private const int _lockErrorCode = 24;

    private const int _maxWriteConflictAttempts = 6;

    private const int _backoffMilliseconds = 50;

    /// <summary>Técnicos visibles para clientes: <c>activo</c>, no ocultos y sin un ocultamiento vigente de la moderación (R-40).</summary>
    internal static FilterDefinition<BsonDocument> VisibleFilter(DateTime nowUtc)
    {
        var filters = Builders<BsonDocument>.Filter;
        return filters.Eq("estado", TechnicianRules.ActiveState) & filters.Eq("oculto", false) & (filters.Exists("ocultoHasta", false) | filters.Lte("ocultoHasta", nowUtc));
    }

    /// <summary>Campos del perfil público: nunca se proyectan <c>tallerDireccion</c>, <c>contactoPublico</c> ni <c>ubicacionBase</c>; <c>usuarioId</c> se lee pero solo sale en el perfil con sesión (<c>tecnicoUsuarioId</c>), nunca en lista, explorar ni mapa.</summary>
    internal static readonly string[] ProfileFields =
    [
        "nombre", "nombreNegocio", "fotoUrl", "nivelVerificacion", "calificacion", "anios", "descripcion", "oficios", "atencion", "radioAtencionKm",
        "coloniaBaseId", "estado", "oculto", "ocultoHasta", "disponibleHasta", "usuarioId",
    ];

    public async Task<TechnicianProfileRecord?> FindByIdAsync(ObjectId id, CancellationToken cancellationToken)
    {
        var projection = Builders<BsonDocument>.Projection.Combine(ProfileFields.Select(f => Builders<BsonDocument>.Projection.Include(f)));
        var document = await Technicians.Find(Builders<BsonDocument>.Filter.Eq("_id", id), new FindOptions { MaxTime = options.Value.QueryMaxTime })
            .Project(projection).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : ToProfile(document);
    }

    internal static TechnicianProfileRecord ToProfile(BsonDocument d) => new(
        d["_id"].AsObjectId,
        Text(d, "nombre") ?? "Técnico",
        Text(d, "nombreNegocio"),
        Text(d, "fotoUrl"),
        Text(d, "nivelVerificacion") ?? TechnicianRules.NoVerification,
        d.TryGetValue("calificacion", out var rating) && rating.IsNumeric ? rating.ToDouble() : null,
        Int(d, "anios"),
        Text(d, "descripcion"),
        d.TryGetValue("oficios", out var trades) && trades.IsBsonArray ? [.. trades.AsBsonArray.Where(v => v.IsString).Select(v => v.AsString)] : [],
        Text(d, "atencion"),
        Int(d, "radioAtencionKm"),
        Text(d, "coloniaBaseId"),
        Text(d, "estado") ?? string.Empty,
        !d.TryGetValue("oculto", out var hidden) || !hidden.IsBoolean || hidden.AsBoolean,
        Date(d, "ocultoHasta"),
        Date(d, "disponibleHasta"),
        Text(d, "usuarioId"));

    private static string? Text(BsonDocument d, string name) => d.TryGetValue(name, out var v) && v.IsString ? v.AsString : null;

    private static int? Int(BsonDocument d, string name) => d.TryGetValue(name, out var v) && v.IsInt32 ? v.AsInt32 : null;

    private static DateTime? Date(BsonDocument d, string name) => d.TryGetValue(name, out var v) && v.IsValidDateTime ? v.ToUniversalTime() : null;

    internal static BsonDocument ToDocument(NewTechnician t)
    {
        var document = new BsonDocument
        {
            ["_id"] = t.Id,
            ["usuarioId"] = t.Sub,
            ["nombre"] = t.Nombre,
            ["oficios"] = new BsonArray(t.Oficios),
            ["atencion"] = t.Atencion,
            ["coloniaBaseId"] = t.ColoniaId,
            ["estado"] = TechnicianRules.ActiveState,
            ["oculto"] = false,
            ["nivelVerificacion"] = TechnicianRules.NoVerification,
            ["disponibleHasta"] = t.CreadoEn,
            ["creadoEn"] = t.CreadoEn,
            ["version"] = 1,
        };
        Add(document, "otroOficio", t.OtroOficio);
        Add(document, "coloniaBaseNombre", t.ColoniaNombre);
        Add(document, "tallerDireccion", t.TallerDireccionCifrada);
        if (t.RadioKm is { } radius) document["radioAtencionKm"] = radius;
        if (t.Centro is { } center)
        {
            document["ubicacionBase"] = new BsonDocument { ["type"] = "Point", ["coordinates"] = new BsonArray { center.Longitude, center.Latitude } };
        }

        Add(document, "nombreNegocio", t.Perfil?.NombreNegocio);
        TechnicianSearchFields.AddTo(document, t.Nombre, t.Perfil?.NombreNegocio);
        Add(document, "descripcion", t.Perfil?.Descripcion);
        if (t.Perfil?.Anios is { } years) document["anios"] = years;
        return document;
    }

    private static void Add(BsonDocument document, string name, string? value)
    {
        if (value is not null) document[name] = value;
    }
}
