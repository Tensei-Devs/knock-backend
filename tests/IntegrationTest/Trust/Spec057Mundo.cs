extern alias IdentityApi;

using System.Security.Cryptography;
using System.Text.Json;
using IdentityApi::Knock.Identity.Api.Hosting.Procesos.TareasProgramadas;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Crypto;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Data;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Services;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Storage;
using Knock.IntegrationTest.Identity;
using Knock.IntegrationTest.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.IntegrationTest.Trust;

/// <summary>Una verificación sembrada en revisión: lo que la prueba necesita para buscar fugas después de la purga. Solo datos ficticios.</summary>
internal sealed record Spec057Verificacion(ObjectId Id, string Sub, string CurpHmac, WrappedVerificationKey Llave, IReadOnlyDictionary<string, byte[]> Fotos);

/// <summary>
/// Spec 057, casos TC-HU-068-01, 04, 05 y 09: un host de Identidad con MongoDB real (documentdb-local), las rutas reales del panel y, si se pide, Azurite real con el
/// <c>AzureVerificationBlobStore</c> de producción. La verificación se siembra con el código de producción: llave de datos de <see cref="CifradoDeVerificacion"/>, fotos confirmadas por
/// <see cref="FotoVerificacionStore.ConfirmAsync"/> (cifradas en el contenedor definitivo) y tareas de <see cref="VerificationPurgeScheduler"/>. Solo datos ficticios.
/// </summary>
internal sealed class Spec057Mundo : IAsyncDisposable
{
    public const string Cuarentena = "verificaciones-cuarentena";
    public const string Definitivo = "verificaciones";
    public const string Ruta = "/api/v1/admin/verificaciones";
    public static readonly string[] Tipos = ["ine_frente", "selfie"];

    private readonly SwitchableVerificationBlobStore _blobs = new();
    private HttpClient? _client;

    private Spec057Mundo()
    {
    }

    public IdentityApiFactory Host { get; private set; } = null!;

    public AzuriteFixture? Azurite { get; private set; }

    public IMongoCollection<BsonDocument> Verificaciones => Host.Database.GetCollection<BsonDocument>(VerificationStore.VerificationsCollection);

    public IMongoCollection<BsonDocument> Auditoria => Host.Database.GetCollection<BsonDocument>("panel_auditoria");

    public IMongoCollection<BsonDocument> Outbox => Host.Database.GetCollection<BsonDocument>("outbox");

    public IMongoCollection<BsonDocument> Tareas => Host.Database.GetCollection<BsonDocument>("tareas_programadas");

    private HttpClient Client => _client ??= Host.CreateClient();

    /// <summary>Arranca el host. <paramref name="baseCompartida"/> pone este host sobre la base de otro (dos instancias del servicio sobre la misma base).</summary>
    public static async Task<Spec057Mundo> StartAsync(bool conAzurite, string? baseCompartida = null)
    {
        var mundo = new Spec057Mundo();
        if (conAzurite)
        {
            mundo.Azurite = await AzuriteFixture.StartAsync();
            mundo._blobs.Use(mundo.Azurite);
            await mundo.Azurite.Container(Cuarentena).CreateIfNotExistsAsync();
            await mundo.Azurite.Container(Definitivo).CreateIfNotExistsAsync();
        }

        var settings = new Dictionary<string, string?>(PanelReportKit.HostSettings);
        if (baseCompartida is not null)
        {
            settings["Mongo:Databases:Identity"] = baseCompartida;
        }

        mundo.Host = await IdentityApiFactory.CreateAsync(settings, services => services.Replace(ServiceDescriptor.Singleton<IVerificationBlobStore>(mundo._blobs)));
        await mundo.Host.Services.GetRequiredService<VerificationStore>().EnsureIndexesAsync(CancellationToken.None);
        return mundo;
    }

    /// <summary>Siembra una verificación básica en revisión, enviada en <paramref name="enviadaEn"/>, con sus dos tareas de la spec 057 programadas desde esa fecha.</summary>
    public async Task<Spec057Verificacion> SeedUnderReviewAsync(DateTime enviadaEn)
    {
        var id = ObjectId.GenerateNewId();
        var sub = Guid.NewGuid().ToString("D");
        var hmac = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var crypto = Host.Services.GetRequiredService<CifradoDeVerificacion>();
        var (key, llave) = await crypto.CreateKeyAsync(CancellationToken.None);
        key.Dispose();
        await Verificaciones.InsertOneAsync(new BsonDocument
        {
            ["_id"] = id,
            ["usuarioId"] = sub,
            ["nivel"] = "basica",
            ["estado"] = "en_revision",
            ["curpHmac"] = hmac,
            ["curpVigente"] = true,
            ["llaveEnvuelta"] = llave.Value,
            ["llaveKekVersion"] = llave.KekVersion,
            ["fotos"] = new BsonArray(Tipos.Select(tipo => new BsonDocument { ["tipo"] = tipo, ["estado"] = "cifrada", ["blob"] = FotoVerificacionStore.BlobName(id, tipo) })),
            ["enviadoEn"] = new BsonDateTime(enviadaEn),
            ["expiraEn"] = new BsonDateTime(enviadaEn.AddDays(7)),
            ["creadoEn"] = new BsonDateTime(enviadaEn.AddMinutes(-10)),
        });

        var fotos = new Dictionary<string, byte[]>();
        if (Azurite is not null)
        {
            var store = Host.Services.GetRequiredService<FotoVerificacionStore>();
            foreach (var tipo in Tipos)
            {
                fotos[tipo] = JpegSintetico();
                await Azurite.Container(Cuarentena).GetBlobClient(FotoVerificacionStore.BlobName(id, tipo)).UploadAsync(BinaryData.FromBytes(fotos[tipo]));
                await store.ConfirmAsync(id, tipo, llave, CancellationToken.None);
            }
        }

        await Host.Services.GetRequiredService<VerificationPurgeScheduler>().ScheduleAsync(null, id, enviadaEn, CancellationToken.None);
        return new Spec057Verificacion(id, sub, hmac, llave, fotos);
    }

    /// <summary>Corre el ejecutor real de tareas de este host hasta que no queda ninguna vencida; devuelve cuántas tomó.</summary>
    public async Task<int> DrainTasksAsync()
    {
        var tomadas = 0;
        while (true)
        {
            using var scope = Host.Services.CreateScope();
            if (!await scope.ServiceProvider.GetRequiredService<EjecutorDeTareasProgramadas>().ExecuteOneAsync(CancellationToken.None))
            {
                return tomadas;
            }

            tomadas++;
        }
    }

    /// <summary>Una cuenta del panel con rol <c>verificador</c> y su token.</summary>
    public async Task<(string Sub, string Token)> VerifierAsync()
    {
        var sub = await PanelReportKit.SeedPanelAccountAsync(Host.Services, ["verificador"]);
        return (sub, PanelReportKit.Token(sub));
    }

    /// <summary>La decisión del panel por su ruta real (spec 053, VER-05).</summary>
    public Task<HttpResponseMessage> DecideAsync(string token, ObjectId id, string decision) =>
        PanelReportKit.SendAsync(Client, HttpMethod.Post, $"{Ruta}/{id}/decision", token, decision == "aprobada" ? new { decision } : new { decision, motivo = "Fotos ilegibles en la prueba" });

    /// <summary>La apertura del panel por su ruta real (spec 053, VER-04): emite los enlaces de 5 minutos.</summary>
    public Task<HttpResponseMessage> OpenAsync(string token, ObjectId id) => PanelReportKit.SendAsync(Client, HttpMethod.Get, $"{Ruta}/{id}", token);

    /// <summary>Una lectura del panel por una ruta relativa cualquiera, como el enlace firmado de una foto (spec 053, VER-06).</summary>
    public Task<HttpResponseMessage> GetAsync(string token, string path) => PanelReportKit.SendAsync(Client, HttpMethod.Get, path, token);

    public async Task<BsonDocument> StoredAsync(ObjectId id) => await Verificaciones.Find(Builders<BsonDocument>.Filter.Eq("_id", id)).SingleAsync();

    public Task<List<BsonDocument>> AuditOfAsync(ObjectId id) => Auditoria.Find(Builders<BsonDocument>.Filter.Eq("recursoId", id.ToString())).ToListAsync();

    /// <summary>Los registros de foto vista de esa verificación: el recurso es <c>{id}:{tipo}</c>, no el id a secas.</summary>
    public Task<List<BsonDocument>> PhotoViewsOfAsync(ObjectId id) =>
        Auditoria.Find(Builders<BsonDocument>.Filter.Regex("recursoId", new BsonRegularExpression($"^{id}:")) & Builders<BsonDocument>.Filter.Eq("evento", "verificacion_foto_vista")).ToListAsync();

    public Task<long> PhotosDeletedEventsAsync(ObjectId id) =>
        Outbox.CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq("tipo", "FotosDeVerificacionBorradas") & Builders<BsonDocument>.Filter.Eq("carga.verificacionId", id.ToString()));

    /// <summary>Los blobs de esa verificación en un contenedor de Azurite.</summary>
    public async Task<IReadOnlyList<string>> BlobsOfAsync(string contenedor, ObjectId id) =>
        [.. (await Azurite!.ListBlobNamesAsync(contenedor)).Where(name => name.StartsWith(id + "/", StringComparison.Ordinal))];

    public static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        JsonElement.Parse(await response.Content.ReadAsStringAsync()).TryGetProperty("code", out var code) ? code.GetString() : null;

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        _blobs.DisposeReal();
        await Host.DisposeAsync();
        if (Azurite is not null)
        {
            await Azurite.DisposeAsync();
        }
    }

    private static byte[] JpegSintetico()
    {
        var bytes = RandomNumberGenerator.GetBytes(1024);
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        return bytes;
    }
}
