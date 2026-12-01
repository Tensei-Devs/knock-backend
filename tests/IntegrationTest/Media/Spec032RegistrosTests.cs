extern alias MarketApi;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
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
            blobNames.AddRange(await RunAsync(Spec032Dobles.Jpeg()));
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
        Spec032Dobles.Registrar(services, subido, _sas);
    },
        new Dictionary<string, string?> { ["Serilog:MinimumLevel:Default"] = "Verbose" });

    private static HttpClient Autenticado(MarketApiFactory factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", GatewayTestSupport.IssueToken(sub: _sub, key: Convert.FromBase64String(MarketApiFactory.SigningKeyBase64)));
        return client;
    }

}
