extern alias MarketApi;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Knock.Contracts.Moderation;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Modules.Media.Data;
using MarketApi::Knock.Market.Api.Modules.Media.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SkiaSharp;
using Xunit;

namespace Knock.IntegrationTest.Media;

/// <summary>
/// Spec 032, CA-22 (R-15): los registros de una subida completa y de una rechazada no contienen la SAS, <c>sig=</c>, el <c>sub</c>, el nombre del blob de
/// cuarentena ni metadatos de la imagen. Host sin contenedores (almacenamiento, almacén de subidas y límites son dobles); se capturan todos los registros del host.
/// </summary>
[Collection(nameof(Spec032RegistrosTests))]
public sealed class Spec032RegistrosTests
{
    private const string _ruta = "/api/v1/imagenes/subidas";
    private const string _sub = "persona-con-sub-reconocible";
    private const string _sas = "sig=firma-secreta-de-prueba";
    private const string _metadato = "metadato-de-camara-reconocible";

    [Fact]
    public async Task CompleteAndRejectedUploads_LeaveNoSasSubQuarantineNameOrMetadataInTheLogs_CA_032_22()
    {
        // El host escribe con Serilog a la consola (AddKnockLogging), que reemplaza la fábrica de registros: un ILoggerProvider agregado a la prueba no recibe nada.
        // Se captura la salida estándar, que es donde sale cada evento.
        using var console = new StringWriter();
        var previous = Console.Out;
        Console.SetOut(console);
        var blobNames = new List<string>();
        try
        {
            blobNames.AddRange(await RunAsync(Jpeg()));
            blobNames.AddRange(await RunAsync(Encoding.UTF8.GetBytes("esto no es una imagen " + _metadato)));
        }
        finally
        {
            Console.SetOut(previous);
        }

        var written = console.ToString();

        written.Should().Contain("responded", "la captura debe estar viva para que la ausencia de datos sea una comprobación");
        written.Should().NotContain(_sas).And.NotContain("sig=").And.NotContain("firma-secreta").And.NotContain(_sub);
        written.Should().NotContain(_metadato).And.NotContain("imagenes-cuarentena/");
        foreach (var blobName in blobNames)
        {
            blobName.Should().NotBeNullOrEmpty();
            written.Should().NotContain(blobName, "el nombre del blob de cuarentena no se registra");
        }
    }

    private static async Task<IReadOnlyList<string>> RunAsync(byte[] subido)
    {
        using var factory = Crear(subido);
        using var client = Autenticado(factory);
        using var content = Cuerpo();
        using var emitted = await client.PostAsync(new Uri(_ruta, UriKind.Relative), content);
        var body = await emitted.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetString();
        using var confirmed = await client.PostAsync(new Uri($"{_ruta}/{id}/confirmar", UriKind.Relative), null);
        confirmed.StatusCode.Should().BeOneOf(System.Net.HttpStatusCode.OK, System.Net.HttpStatusCode.UnprocessableEntity);
        return [new Uri(body.GetProperty("urlSubida").GetString()!).Segments[^1]];
    }

    private static StringContent Cuerpo() => new("""{"proposito":"trabajo","tipoContenido":"image/jpeg","tamanoBytes":1000}""", Encoding.UTF8, "application/json");

    private static MarketApiFactory Crear(byte[] subido) => MarketApiFactory.CreateOffline(
        services =>
    {
        var reloj = TimeProvider.System;
        services.RemoveAll<IContentModerator>();
        services.AddSingleton<IContentModerator>(new ModeradorQuePermite());
        services.AddSingleton<IAlmacenBlob>(new AlmacenDoble(subido));
        services.AddSingleton<ISubidasImagenStore>(new SubidasImagenMemoriaStore());
        services.AddSingleton(new LimitesImagen(new ContadorVentanaMemoria(reloj), new ContadorVentanaMemoria(reloj)));
    },
        new Dictionary<string, string?> { ["Serilog:MinimumLevel:Default"] = "Verbose" });

    private static HttpClient Autenticado(MarketApiFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", GatewayTestSupport.IssueToken(sub: _sub, key: Convert.FromBase64String(MarketApiFactory.SigningKeyBase64)));
        return client;
    }

    private static byte[] Jpeg()
    {
        using var bitmap = new SKBitmap(200, 100);
        bitmap.Erase(SKColors.Red);
        using var imagen = SKImage.FromBitmap(bitmap);
        using var datos = imagen.Encode(SKEncodedImageFormat.Jpeg, 90);
        return datos.ToArray();
    }

    private sealed class ModeradorQuePermite : IContentModerator
    {
        public Task<ModerationResult> ReviewTextAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult(new ModerationResult(ModerationOutcome.Allowed));

        public Task<ModerationResult> ReviewImageAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken) =>
            Task.FromResult(new ModerationResult(ModerationOutcome.Allowed));
    }

    private sealed class AlmacenDoble(byte[] subido) : IAlmacenBlob
    {
        public Task<EnlaceSubida> CrearEnlaceSubidaAsync(string nombreBlob, string tipoContenido, CancellationToken cancellationToken) =>
            Task.FromResult(new EnlaceSubida(
                new Uri($"https://stprueba.blob.core.windows.net/imagenes-cuarentena/{nombreBlob}?sp=cw&{_sas}"),
                DateTimeOffset.UtcNow.AddMinutes(5),
                new Dictionary<string, string> { ["x-ms-blob-type"] = "BlockBlob", ["Content-Type"] = tipoContenido }));

        public Task<PropiedadesBlob?> ObtenerPropiedadesAsync(string nombreBlob, CancellationToken cancellationToken) =>
            Task.FromResult<PropiedadesBlob?>(new PropiedadesBlob(subido.Length, "etag"));

        public Task<byte[]?> DescargarAsync(string nombreBlob, PropiedadesBlob esperado, int maximoBytes, CancellationToken cancellationToken) => Task.FromResult<byte[]?>(subido);

        public Task<bool> PublicarAsync(string ruta, byte[] bytes, CancellationToken cancellationToken) => Task.FromResult(true);

        public Task BorrarCuarentenaAsync(string nombreBlob, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
