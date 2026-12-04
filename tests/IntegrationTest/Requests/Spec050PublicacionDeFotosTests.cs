extern alias MarketApi;

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using AwesomeAssertions;
using Knock.Contracts.Moderation;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Common.Bandeja;
using MarketApi::Knock.Market.Api.Modules.Media.Data;
using MarketApi::Knock.Market.Api.Modules.Media.Services;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using SkiaSharp;
using Xunit;

namespace Knock.IntegrationTest.Requests;

/// <summary>
/// Spec 050, VIS-11 (CA-51), y spec 046 (R-44 y R-49): las fotos de un trabajo de punta a punta, con MongoDB y Azurite reales, el módulo de archivos real y el despachador de la
/// bandeja real: el técnico las sube y termina la visita, el cliente las ve, autoriza, salen en el perfil y en Explorar, y al revocar dejan de estar disponibles. Solo la moderación
/// y la firma del enlace privado (que Azurite no hace) son de mentira. Solo datos ficticios; las corre el CI.
/// </summary>
public sealed class Spec050PublicacionDeFotosTests
{
    private const string _publicContainer = "imagenes-publicas";
    private static readonly MediaOptions _media = new();

    [Fact]
    public async Task Autorizar_Publica_En_Perfil_Y_Explorar_Y_Revocar_Retira_Todo_CA_050_51_CA_050_F02_CA_050_F03()
    {
        await using var setup = await Setup.StartAsync();
        var (host, visit) = (setup.Host, setup.Visit);

        // Antes de autorizar: el cliente ve las fotos y el texto; nadie más ve nada.
        var seen = await setup.ClientWorkAsync();
        seen.GetProperty("descripcion").GetString().Should().Be(Spec050Host.Work);
        seen.GetProperty("fotos").GetArrayLength().Should().Be(2);
        (await setup.ProfilePhotosAsync()).Should().BeEmpty();
        (await setup.ExplorePhotosAsync()).Should().BeEmpty();
        (await setup.PublicBlobsAsync()).Should().BeEmpty();

        await setup.PermitAsync(true);
        await setup.DispatchAsync();

        var blobs = await setup.PublicBlobsAsync();
        blobs.Should().HaveCount(2).And.OnlyContain(name => name.StartsWith("trabajo/", StringComparison.Ordinal));
        (await setup.PublicCacheControlsAsync(blobs)).Should().OnlyContain(value => value == "no-cache", "una foto revocada no puede seguir saliendo de una caché");
        var profile = await setup.ProfilePhotosAsync();
        profile.Should().HaveCount(2);
        profile.Select(p => p.GetProperty("url").GetString()).Should().OnlyContain(url => blobs.Any(name => url != null && url.EndsWith(name, StringComparison.Ordinal)));
        profile[0].GetProperty("titulo").GetString().Should().Be(Spec050Host.Work);
        var explore = await setup.ExplorePhotosAsync();
        explore.Should().HaveCount(2);
        explore[0].GetProperty("tecnicoId").GetString().Should().Be(visit.Technician.Id.ToString());
        explore[0].GetProperty("tecnicoNombre").GetString().Should().NotBeNullOrWhiteSpace();
        explore[0].GetProperty("calificacion").GetDouble().Should().Be(4.5);

        // Reintento del mismo evento: ni blobs ni documentos repetidos.
        await setup.RedeliverAsync();
        (await setup.PublicBlobsAsync()).Should().BeEquivalentTo(blobs);
        (await setup.PhotoDocumentsAsync()).Should().Be(2);

        // Revocar se cumple al responder, sin esperar al despachador.
        await setup.PermitAsync(false);
        (await setup.PublicBlobsAsync()).Should().BeEmpty();
        (await setup.PhotoDocumentsAsync()).Should().Be(0);
        (await setup.ProfilePhotosAsync()).Should().BeEmpty();
        (await setup.ExplorePhotosAsync()).Should().BeEmpty();

        // El evento viejo de «autorizar» que llegue tarde no vuelve a publicar: manda el permiso vigente.
        await setup.RedeliverAsync();
        (await setup.PublicBlobsAsync()).Should().BeEmpty();
        (await host.VisitDocAsync(visit.VisitId))["permisoPublicarFotos"].AsBoolean.Should().BeFalse();
    }

    [Fact]
    public async Task Moderacion_Caida_Reintenta_Y_Rechazada_No_Publica_CA_050_51()
    {
        await using var setup = await Setup.StartAsync();
        setup.Moderation.Images = ModerationDecision.Unavailable;
        await setup.PermitAsync(true);
        await setup.DispatchAsync();

        (await setup.PublicBlobsAsync()).Should().BeEmpty("sin moderación no se publica");
        var pending = (await setup.Host.OutboxEventsOfTypeAsync("PermisoFotosCambiado")).Single();
        pending["estado"].AsString.Should().Be("pendiente");

        setup.Moderation.Images = ModerationDecision.Rejected;
        await setup.RedeliverAsync();

        (await setup.PublicBlobsAsync()).Should().BeEmpty("una foto rechazada no se publica");
        (await setup.PhotoDocumentsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Titulo_Rechazado_Publica_La_Foto_Sin_Titulo_CA_050_51()
    {
        await using var setup = await Setup.StartAsync();
        setup.Moderation.Texts = ModerationDecision.Rejected;

        await setup.PermitAsync(true);
        await setup.DispatchAsync();

        var profile = await setup.ProfilePhotosAsync();
        profile.Should().HaveCount(2);
        profile.Select(photo => photo.GetRawText()).Should().OnlyContain(json => !json.Contains("\"titulo\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Permiso_Anterior_A_Las_Fotos_No_Cuenta_Y_Solo_El_Cliente_Las_Ve_CA_050_F01()
    {
        await using var setup = await Setup.StartAsync(permitBeforeFinishing: true);

        await setup.DispatchAsync();

        (await setup.PublicBlobsAsync()).Should().BeEmpty("no se autoriza lo que no se ha visto");
        using var asTechnician = await setup.Host.VisitAsync(setup.Visit.VisitId, setup.Visit.Technician.Sub);
        (await Spec020Host.ReadAsync(asTechnician)).TryGetProperty("trabajoRealizado", out _).Should().BeFalse();
        using var asStranger = await setup.Host.VisitAsync(setup.Visit.VisitId, Guid.NewGuid().ToString("D"));
        asStranger.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Eliminar_La_Cuenta_Del_Tecnico_Borra_Las_Copias_Publicas_CA_050_51()
    {
        await using var setup = await Setup.StartAsync();
        await setup.PermitAsync(true);
        await setup.DispatchAsync();

        using var scope = setup.Host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MarketApi::Knock.Market.Api.Modules.Tecnicos.ITecnicosApi>()
            .AnonymizeProfileAsync(setup.Visit.Technician.Sub, CancellationToken.None);

        (await setup.PublicBlobsAsync()).Should().BeEmpty();
        (await setup.PhotoDocumentsAsync()).Should().Be(0);
    }

    private sealed class FakeModeration : IContentModeration
    {
        public ModerationDecision Texts { get; set; } = ModerationDecision.Approved;

        public ModerationDecision Images { get; set; } = ModerationDecision.Approved;

        public Task<ModerationVerdict> ModerateTextAsync(TextModerationRequest request, CancellationToken cancellationToken) => Task.FromResult(new ModerationVerdict(Texts, []));

        public Task<ModerationVerdict> ModerateImageAsync(ImageModerationRequest request, CancellationToken cancellationToken) => Task.FromResult(new ModerationVerdict(Images, []));
    }

    private sealed class UnsignedReadLinks(AzuriteFixture azurite) : IAlmacenLectura
    {
        public Task<EnlaceSubida> CrearEnlaceLecturaAsync(string contenedor, string nombreBlob, CancellationToken cancellationToken) =>
            Task.FromResult(new EnlaceSubida(azurite.Container(contenedor).GetBlobClient(nombreBlob).Uri, DateTimeOffset.UtcNow.AddMinutes(5), new Dictionary<string, string>()));
    }

    private sealed class Setup : IAsyncDisposable
    {
        private AzuriteFixture _azurite = null!;

        public Spec020Host Host { get; private set; } = null!;

        public FakeModeration Moderation { get; } = new();

        public ConfirmedVisit Visit { get; private set; } = null!;

        /// <summary>Una visita terminada por la API con dos fotos subidas y confirmadas por el técnico.</summary>
        public static async Task<Setup> StartAsync(bool permitBeforeFinishing = false)
        {
            var setup = new Setup();
            await setup.InitializeAsync(permitBeforeFinishing);
            return setup;
        }

        private async Task InitializeAsync(bool permitBeforeFinishing)
        {
            var azurite = _azurite = await AzuriteFixture.StartAsync();
            await azurite.Container(_publicContainer).CreateIfNotExistsAsync();
            var host = Host = await Spec020Host.StartAsync(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:KnockBlob"] = azurite.ConnectionString,
                    ["Mongo:Databases:Media"] = "media_it_" + Guid.NewGuid().ToString("N")[..12],
                    ["Imagenes:BaseUrlPublica"] = "https://imagenes.example.test/imagenes-publicas",
                    ["Imagenes:LlaveBusqueda"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                },
                services =>
                {
                    // El host no trae Redis: los límites por persona de la confirmación van con el contador en memoria.
                    services.AddSingleton(new LimitesImagen(new ContadorVentanaMemoria(TimeProvider.System), new ContadorVentanaMemoria(TimeProvider.System)));
                    services.AddSingleton<IContentModeration>(Moderation);
                    services.AddSingleton<IAlmacenLectura>(new UnsignedReadLinks(azurite));
                });
            var visit = Visit = await host.InProgressVisitAsync();
            if (permitBeforeFinishing)
            {
                (await host.PutPermissionAsync(visit.VisitId, host.ClientSub, new { permiso = true })).EnsureSuccessStatusCode();
            }

            var photos = new[]
            {
                await UploadAsync(host, azurite, visit.Technician.Sub, SKColors.SteelBlue),
                await UploadAsync(host, azurite, visit.Technician.Sub, SKColors.DarkOrange),
            };
            (await host.PostAsync(visit.VisitId, "terminar", visit.Technician.Sub, new { descripcion = Spec050Host.Work, fotos = photos })).EnsureSuccessStatusCode();
        }

        public async Task PermitAsync(bool allowed) =>
            (await Host.PutPermissionAsync(Visit.VisitId, Host.ClientSub, new { permiso = allowed })).EnsureSuccessStatusCode();

        /// <summary>Corre el despachador real hasta que no quede nada vencido (los avisos a otros servicios fallan aquí y quedan para después).</summary>
        public async Task DispatchAsync()
        {
            for (var step = 0; step < 100; step++)
            {
                using var scope = Host.Services.CreateScope();
                if (!await scope.ServiceProvider.GetRequiredService<DespachadorDeBandeja>().DispatchOneAsync(CancellationToken.None))
                {
                    return;
                }
            }
        }

        /// <summary>Vuelve a dejar vencidos los eventos del permiso, como un reintento o una entrega repetida.</summary>
        public async Task RedeliverAsync()
        {
            await Host.Database.GetCollection<BsonDocument>("outbox").UpdateManyAsync(
                Builders<BsonDocument>.Filter.Eq("tipo", "PermisoFotosCambiado"),
                Builders<BsonDocument>.Update.Set("estado", "pendiente").Unset("programadaPara").Unset("reservadaHasta").Unset("limpiarEn"));
            await DispatchAsync();
        }

        public async Task<JsonElement> ClientWorkAsync()
        {
            using var response = await Host.VisitAsync(Visit.VisitId);
            return (await Spec020Host.ReadAsync(response)).GetProperty("trabajoRealizado");
        }

        public async Task<IReadOnlyList<JsonElement>> ProfilePhotosAsync()
        {
            using var response = await Host.SendAsync(HttpMethod.Get, $"/api/v1/tecnicos/{Visit.Technician.Id}/fotos-trabajos", Host.ClientSub);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return [.. (await Spec020Host.ReadAsync(response)).GetProperty("fotos").EnumerateArray()];
        }

        public async Task<IReadOnlyList<JsonElement>> ExplorePhotosAsync()
        {
            using var response = await Host.SendAsync(HttpMethod.Get, "/api/v1/explorar", Host.ClientSub);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            return [.. (await Spec020Host.ReadAsync(response)).GetProperty("trabajosReales").EnumerateArray()];
        }

        public Task<IReadOnlyList<string>> PublicBlobsAsync() => _azurite.ListBlobNamesAsync(_publicContainer);

        public async Task<IReadOnlyList<string>> PublicCacheControlsAsync(IEnumerable<string> names)
        {
            var container = _azurite.Container(_publicContainer);
            var properties = await Task.WhenAll(names.Select(name => container.GetBlobClient(name).GetPropertiesAsync()));
            return [.. properties.Select(p => p.Value.CacheControl)];
        }

        public Task<long> PhotoDocumentsAsync() =>
            Host.Database.GetCollection<BsonDocument>("fotos_trabajos").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);

        public async ValueTask DisposeAsync()
        {
            await Host.DisposeAsync();
            await _azurite.DisposeAsync();
        }

        private static async Task<string> UploadAsync(Spec020Host host, AzuriteFixture azurite, string owner, SKColor color)
        {
            using var bitmap = new SKBitmap(new SKImageInfo(320, 240));
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(color);
            using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 85);
            var bytes = data.ToArray();
            var media = host.Services.GetRequiredService<MediaService>();
            var id = (await media.CreateUploadAsync(owner, "trabajo", "image/jpeg", bytes.Length, CancellationToken.None)).Value!.Id;
            var key = (await host.Services.GetRequiredService<IMediaFileStore>().FindAsync(id, CancellationToken.None))!.File.QuarantineBlob;
            var quarantine = azurite.Container(_media.QuarantineContainer);
            await quarantine.CreateIfNotExistsAsync();
            await quarantine.GetBlobClient(key).UploadAsync(BinaryData.FromBytes(bytes));
            using var confirmed = await host.SendAsync(HttpMethod.Post, $"/api/v1/imagenes/subidas/{id:N}/confirmar", owner);
            confirmed.EnsureSuccessStatusCode();
            return id.ToString("N");
        }
    }
}
