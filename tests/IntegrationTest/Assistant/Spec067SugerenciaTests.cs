extern alias MarketApi;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Azure.Core;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Modules.Assistant.Data;
using MarketApi::Knock.Market.Api.Modules.Assistant.Services.Vision;
using MarketApi::Knock.Market.Api.Modules.Catalog;
using MarketApi::Knock.Market.Api.Modules.Media;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Knock.IntegrationTest.Assistant;

/// <summary>
/// Spec 067, canal HTTP completo sin contenedores: el cliente real de Azure AI Vision habla con un servidor simulado; las fotos, el catálogo y los topes son dobles (los topes sobre Redis real se
/// prueban en <c>Spec067TopesRedisTests</c>). Ninguna prueba llama a Azure.
/// </summary>
public sealed class Spec067SugerenciaTests
{
    private const string _route = "/api/v1/asistente/sugerencia-oficio";
    private const string _foto = "0123456789abcdef0123456789abcdef";
    private const string _texto = "gotea la llave del fregadero";
    private const string _sub = "11111111-2222-3333-4444-555555555555";
    private static readonly byte[] _jpeg = [0xFF, 0xD8, 0xFF, 0xDB, 1, 2, 3, 4, 0xFF, 0xD9];

    private const string _fontaneria = """{"modelVersion":"2023-10-01","tagsResult":{"values":[{"name":"plumbing","confidence":0.97},{"name":"tap","confidence":0.93},{"name":"electrical wiring","confidence":0.7},{"name":"engine","confidence":0.65},{"name":"cake","confidence":0.99}]}}""";

    private static string Cuerpo(string? archivoId = _foto, string? texto = null, bool? consentimiento = true) =>
        JsonSerializer.Serialize(new Dictionary<string, object?> { ["archivoId"] = archivoId, ["texto"] = texto, ["consentimientoAnalisisFoto"] = consentimiento }.Where(p => p.Value is not null).ToDictionary());

    private sealed class AzureSimulado : HttpMessageHandler
    {
        public Func<HttpResponseMessage> Respuesta { get; set; } = () => Json(_fontaneria);

        public TimeSpan Demora { get; set; }

        public ConcurrentQueue<(string Url, string? Autorizacion, string? Tipo, byte[] Cuerpo, string Encabezados)> Recibidas { get; } = new();

        public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Recibidas.Enqueue((request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), request.Content.Headers.ContentType?.MediaType, body, request.Headers.ToString()));
            await Task.Delay(Demora, cancellationToken);
            return Respuesta();
        }
    }

    private sealed class Credencial : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) => new("token-de-identidad", DateTimeOffset.UtcNow.AddHours(1));

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) => new(GetToken(requestContext, cancellationToken));
    }

    private sealed class Fotos : IMediaApi
    {
        public int Lecturas;

        public Task<bool> IsReadyAndOwnedByAsync(Guid fileId, string ownerId, CancellationToken cancellationToken) => Task.FromResult(Propia(fileId, ownerId));

        public Task<bool> IsReadyOwnedAndUsedForAsync(Guid fileId, string ownerId, string use, CancellationToken cancellationToken) => Task.FromResult(Propia(fileId, ownerId) && use == "solicitud");

        public Task<byte[]?> ReadReducedPhotoAsync(Guid fileId, string ownerId, string use, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Lecturas);
            return Task.FromResult(Propia(fileId, ownerId) && use == "solicitud" ? _jpeg : null);
        }

        public Task<IReadOnlyList<(Guid FileId, Uri Url, DateTimeOffset ExpiresAt)>> CreateReadLinksAsync(IReadOnlyList<Guid> fileIds, string use, string requesterSub, CancellationToken cancellationToken) =>
            throw new NotSupportedException("La sugerencia nunca crea enlaces.");

        private static bool Propia(Guid fileId, string ownerId) => fileId == Guid.ParseExact(_foto, "N") && ownerId == _sub;
    }

    private sealed class Catalogo : ICatalogApi
    {
        public List<(string, string)> Activos { get; } = [("ele", "Electricidad"), ("mec", "Mecánica"), ("plo", "Plomería")];

        public string ModuleName => "Catalog";

        public Task<IReadOnlyList<(string Clave, string Nombre)>> ListActiveTradesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<(string, string)>>(Activos);

        public Task<IReadOnlyList<(string Clave, string Nombre)>> DetectTradesByTextAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<(string, string)>>(text.Contains("llave", StringComparison.Ordinal) ? [("plo", "Plomería")] : []);

        public Task<string?> FindNeighborhoodAtAsync(double latitude, double longitude, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<string>> FindNeighborhoodsByPostalCodeAsync(string postalCode, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> NeighborhoodExistsAsync(string coloniaId, string cp, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<(string Nombre, string Modalidad)?> FindActiveTradeAsync(string clave, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<(string Nombre, string Cp)?> FindNeighborhoodAsync(string coloniaId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class Topes(int cupo = int.MaxValue) : IConsumoSugerencia
    {
        private int _usadas;

        public ReservaDeSugerencia? Forzada { get; set; }

        public Task<ReservaDeSugerencia> ReservarAsync(string sub, CancellationToken cancellationToken) =>
            Task.FromResult(Forzada ?? (Interlocked.Increment(ref _usadas) <= cupo ? ReservaDeSugerencia.Reservada : ReservaDeSugerencia.TopeAgotado));
    }

    private sealed class Escenario : IDisposable
    {
        public AzureSimulado Azure { get; } = new();

        public Fotos Fotos { get; } = new();

        public Catalogo Catalogo { get; } = new();

        public MarketApiFactory Factory { get; }

        public Escenario(bool habilitado = true, Topes? topes = null, int tiempo = 5)
        {
            Factory = MarketApiFactory.CreateOffline(
                services =>
                {
                    services.AddSingleton<TokenCredential>(new Credencial());
                    services.AddSingleton<IMediaApi>(Fotos);
                    services.AddSingleton<ICatalogApi>(Catalogo);
                    services.AddSingleton<IConsumoSugerencia>(topes ?? new Topes());
                    services.AddHttpClient<IClasificadorDeFoto, AzureVisionClasificador>(http => http.BaseAddress = new Uri("https://vision.example.invalid/"))
                        .ConfigurePrimaryHttpMessageHandler(() => Azure);
                },
                new Dictionary<string, string?>
                {
                    ["SugerenciaOficio:Habilitado"] = habilitado ? "true" : "false",
                    ["SugerenciaOficio:Vision:Endpoint"] = "https://vision.example.invalid/",
                    ["SugerenciaOficio:TiempoMaximoSegundos"] = tiempo.ToString(System.Globalization.CultureInfo.InvariantCulture),
                });
        }

        public HttpClient Cliente(bool conToken = true)
        {
            var client = Factory.CreateClient();
            if (conToken)
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                    "Bearer", GatewayTestSupport.IssueToken(sub: _sub, key: Convert.FromBase64String(MarketApiFactory.SigningKeyBase64)));
            }

            return client;
        }

        public async Task<(HttpResponseMessage Respuesta, JsonElement Json)> Pedir(string cuerpo)
        {
            using var client = Cliente();
            using var content = new StringContent(cuerpo, Encoding.UTF8, "application/json");
            var response = await client.PostAsync(new Uri(_route, UriKind.Relative), content);
            var text = await response.Content.ReadAsStringAsync();
            return (response, JsonElement.Parse(text.Length == 0 ? "{}" : text));
        }

        public void Dispose() => Factory.Dispose();
    }

    private static string[] Claves(JsonElement json) => [.. json.GetProperty("sugerencias").EnumerateArray().Select(s => s.GetProperty("oficioClave").GetString()!)];

    private static void Respaldo(JsonElement json, string fuente, string motivo)
    {
        json.GetProperty("fuente").GetString().Should().Be(fuente);
        json.GetProperty("motivoRespaldo").GetString().Should().Be(motivo);
        json.GetProperty("estado").GetString().Should().Be(fuente == "ninguna" ? "sin_sugerencia" : "sugerido");
        foreach (var item in json.GetProperty("sugerencias").EnumerateArray())
        {
            item.TryGetProperty("puntaje", out _).Should().BeFalse("el puntaje solo viene con azure_vision (R-08)");
        }
    }

    [Fact]
    public async Task Foto_Propia_Con_Etiquetas_Sugiere_Oficios_Ordenados_CA_067_01()
    {
        using var escenario = new Escenario();

        var (response, json) = await escenario.Pedir(Cuerpo(texto: "se fue la luz en la casa"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.ToString().Should().Be("no-store, private");
        json.GetProperty("fuente").GetString().Should().Be("azure_vision", "con texto y foto manda Azure (R-08)");
        json.GetProperty("estado").GetString().Should().Be("sugerido");
        json.TryGetProperty("motivoRespaldo", out _).Should().BeFalse();
        Claves(json).Should().Equal("plo", "ele", "mec");
        var scores = json.GetProperty("sugerencias").EnumerateArray().Select(s => s.GetProperty("puntaje").GetDouble()).ToArray();
        scores.Should().BeInDescendingOrder().And.OnlyContain(v => v >= 0.5 && v <= 1);
        json.GetProperty("sugerencias")[0].GetProperty("nombre").GetString().Should().Be("Plomería");
    }

    [Fact]
    public async Task A_Azure_Solo_Salen_Los_Bytes_Con_Identidad_Administrada_CA_067_02()
    {
        using var escenario = new Escenario();

        await escenario.Pedir(Cuerpo(texto: _texto));

        var sent = escenario.Azure.Recibidas.Should().ContainSingle().Subject;
        sent.Url.Should().Be("https://vision.example.invalid/computervision/imageanalysis:analyze?api-version=2023-10-01&features=tags&language=en");
        sent.Cuerpo.Should().Equal(_jpeg);
        sent.Tipo.Should().Be("application/octet-stream");
        sent.Autorizacion.Should().Be("Bearer token-de-identidad");
        var everything = sent.Url + sent.Encabezados;
        everything.Should().NotContain(_sub).And.NotContain(_foto).And.NotContain("fregadero").And.NotContain("sig=").And.NotContain("Ocp-Apim");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Sin_Consentimiento_422_Y_No_Se_Toca_La_Foto_CA_067_03(bool? consentimiento)
    {
        using var escenario = new Escenario();

        var (response, json) = await escenario.Pedir(Cuerpo(consentimiento: consentimiento));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        json.GetProperty("errors").TryGetProperty("consentimientoAnalisisFoto", out _).Should().BeTrue();
        escenario.Fotos.Lecturas.Should().Be(0);
        escenario.Azure.Recibidas.Should().BeEmpty();
    }

    [Fact]
    public async Task Foto_Ajena_O_Inexistente_404_Uniforme_Sin_Llamada_CA_067_04()
    {
        // De otro uso y no lista responden igual: IMediaApi devuelve lo mismo (MediaApi, prueba unitaria CA_067_04).
        using var escenario = new Escenario();

        var (first, a) = await escenario.Pedir(Cuerpo(archivoId: "ffffffffffffffffffffffffffffffff", texto: _texto));
        var (second, b) = await escenario.Pedir(Cuerpo(archivoId: "00000000000000000000000000000000", texto: _texto));

        first.StatusCode.Should().Be(HttpStatusCode.NotFound);
        second.StatusCode.Should().Be(HttpStatusCode.NotFound);
        a.GetProperty("code").GetString().Should().Be("photo_not_found");
        b.GetProperty("code").GetString().Should().Be("photo_not_found");
        escenario.Azure.Recibidas.Should().BeEmpty();
    }

    [Fact]
    public async Task Apagado_No_Lee_La_Foto_Y_Responde_Con_Sinonimos_CA_067_05()
    {
        using var escenario = new Escenario(habilitado: false);

        var (withText, a) = await escenario.Pedir(Cuerpo(texto: _texto));
        var (withoutText, b) = await escenario.Pedir(Cuerpo());

        withText.StatusCode.Should().Be(HttpStatusCode.OK);
        withoutText.StatusCode.Should().Be(HttpStatusCode.OK);
        Respaldo(a, "sinonimos", "disabled");
        Claves(a).Should().Equal("plo");
        Respaldo(b, "ninguna", "disabled");
        Claves(b).Should().BeEmpty();
        escenario.Fotos.Lecturas.Should().Be(0);
        escenario.Azure.Recibidas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, 1)]
    [InlineData(HttpStatusCode.Forbidden, 1)]
    [InlineData(HttpStatusCode.TooManyRequests, 2)]
    [InlineData(HttpStatusCode.InternalServerError, 2)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 2)]
    public async Task Falla_De_Azure_Nunca_Es_5xx_CA_067_05(HttpStatusCode status, int intentos)
    {
        using var escenario = new Escenario();
        escenario.Azure.Respuesta = () => AzureSimulado.Json("{}", status);

        var (response, json) = await escenario.Pedir(Cuerpo(texto: _texto));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Respaldo(json, "sinonimos", "unavailable");
        escenario.Azure.Recibidas.Should().HaveCount(intentos, "un reintento solo ante 429 o 5xx (R-05)");
    }

    [Fact]
    public async Task Tiempo_Agotado_Y_Cuerpo_Ilegible_Van_Al_Respaldo_CA_067_05()
    {
        using var slow = new Escenario(tiempo: 1);
        slow.Azure.Demora = TimeSpan.FromSeconds(10);
        using var broken = new Escenario();
        broken.Azure.Respuesta = () => AzureSimulado.Json("<html>");

        var (first, a) = await slow.Pedir(Cuerpo(texto: _texto));
        var (second, b) = await broken.Pedir(Cuerpo());

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        Respaldo(a, "sinonimos", "unavailable");
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        Respaldo(b, "ninguna", "unavailable");
    }

    [Fact]
    public async Task Tras_Cinco_Fallos_El_Cortacircuito_Evita_Llamar_CA_067_05()
    {
        using var escenario = new Escenario();
        escenario.Azure.Respuesta = () => AzureSimulado.Json("{}", HttpStatusCode.Forbidden);
        for (var i = 0; i < 5; i++)
        {
            await escenario.Pedir(Cuerpo(texto: _texto));
        }

        var (response, json) = await escenario.Pedir(Cuerpo(texto: _texto));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Respaldo(json, "sinonimos", "unavailable");
        escenario.Azure.Recibidas.Should().HaveCount(5);
    }

    [Theory]
    [InlineData("TopeAgotado", "limit")]
    [InlineData("NoDisponible", "unavailable")]
    public async Task Tope_Agotado_O_Redis_Caido_No_Llaman_A_Azure_CA_067_05(string reserva, string motivo)
    {
        using var escenario = new Escenario(topes: new Topes { Forzada = Enum.Parse<ReservaDeSugerencia>(reserva) });

        var (response, json) = await escenario.Pedir(Cuerpo(texto: _texto));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Respaldo(json, "sinonimos", motivo);
        escenario.Azure.Recibidas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, "sinonimos", "limit")]
    [InlineData(2, "azure_vision", null)]
    public async Task Reintento_Reserva_Otro_Cupo_CA_067_08(int cupo, string fuente, string? motivo)
    {
        using var escenario = new Escenario(topes: new Topes(cupo));
        escenario.Azure.Respuesta = () => escenario.Azure.Recibidas.Count == 1
            ? AzureSimulado.Json("{}", HttpStatusCode.ServiceUnavailable)
            : AzureSimulado.Json(_fontaneria);

        var (response, json) = await escenario.Pedir(Cuerpo(texto: _texto));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        if (motivo is null)
        {
            json.GetProperty("fuente").GetString().Should().Be(fuente);
        }
        else
        {
            Respaldo(json, fuente, motivo);
        }

        escenario.Azure.Recibidas.Should().HaveCount(cupo);
    }

    [Fact]
    public async Task Solo_Texto_No_Llama_A_Azure_CA_067_05()
    {
        using var escenario = new Escenario();

        var (response, json) = await escenario.Pedir(Cuerpo(archivoId: null, texto: _texto, consentimiento: null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Respaldo(json, "sinonimos", "no_match");
        escenario.Azure.Recibidas.Should().BeEmpty();
        escenario.Fotos.Lecturas.Should().Be(0);
    }

    [Fact]
    public async Task Etiquetas_Bajo_El_Umbral_Son_No_Match_CA_067_06()
    {
        using var escenario = new Escenario();
        escenario.Azure.Respuesta = () => AzureSimulado.Json("""{"tagsResult":{"values":[{"name":"plumbing","confidence":0.2},{"name":"cake","confidence":0.99}]}}""");

        var (_, withText) = await escenario.Pedir(Cuerpo(texto: _texto));
        var (_, withoutText) = await escenario.Pedir(Cuerpo());

        Respaldo(withText, "sinonimos", "no_match");
        Respaldo(withoutText, "ninguna", "no_match");
    }

    [Fact]
    public async Task Oficio_Desactivado_No_Aparece_CA_067_07()
    {
        using var escenario = new Escenario();
        escenario.Catalogo.Activos.RemoveAll(o => o.Item1 == "plo");

        var (_, json) = await escenario.Pedir(Cuerpo());

        Claves(json).Should().Equal("ele", "mec");
    }

    [Fact]
    public async Task Llamadas_Simultaneas_No_Pasan_El_Tope_CA_067_08()
    {
        using var escenario = new Escenario(topes: new Topes(cupo: 3));

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => escenario.Pedir(Cuerpo())));

        results.Should().OnlyContain(r => r.Respuesta.StatusCode == HttpStatusCode.OK);
        results.Count(r => r.Json.GetProperty("fuente").GetString() == "azure_vision").Should().Be(3);
        escenario.Azure.Recibidas.Should().HaveCount(3);
    }

    [Fact]
    public async Task Los_Registros_No_Llevan_Foto_Etiquetas_Texto_Ni_Persona_CA_067_10()
    {
        var logs = await ConsoleCapture.RunAsync(async () =>
        {
            using var escenario = new Escenario();
            using var failing = new Escenario();
            failing.Azure.Respuesta = () => AzureSimulado.Json("""{"error":{"message":"plumbing gotea"}}""", HttpStatusCode.InternalServerError);
            await escenario.Pedir(Cuerpo(texto: _texto));
            await failing.Pedir(Cuerpo(texto: _texto));
            await escenario.Pedir(Cuerpo(archivoId: "ffffffffffffffffffffffffffffffff", texto: _texto));
            await escenario.Pedir(Cuerpo(archivoId: null, texto: _texto, consentimiento: null));
        });

        logs.Should().Contain("azure_vision").And.Contain("unavailable");
        logs.Should().NotContain(_sub).And.NotContain(_foto).And.NotContain("fregadero").And.NotContain("plumbing").And.NotContain("gotea");
    }
}
