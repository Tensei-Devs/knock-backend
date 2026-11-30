using System.Net;
using System.Text;
using AwesomeAssertions;
using Knock.Market.Api.Modules.Assistant;
using Knock.Market.Api.Modules.Assistant.Services;
using Knock.Market.Api.Modules.Media;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Knock.UnitTest.Assistant;

/// <summary>Spec 052, enmienda 2026-11-30 (R-E02 y R-E05): Mercado pide el texto a Mensajería con su credencial y falla cerrado. Spec 024, R-04: la foto sale por <c>IMediaApi</c>.</summary>
public sealed class Spec052ConversacionRealTests
{
    private const string _conversation = "0123456789abcdef01234567";
    private static readonly string _key = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return respond(request);
        }
    }

    private sealed class Clients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static Handler Answers(HttpStatusCode status, string body = "") =>
        new(_ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") }));

    private static AsistenteConversacionesReal Port(Handler handler, bool url = true, bool key = true) => new(
        new Clients(handler),
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Services:Messaging:BaseUrl"] = url ? "http://knock-messaging" : null,
            ["Services:Messaging:InternalKey"] = key ? _key : null,
        }).Build(),
        TimeProvider.System);

    [Fact]
    public async Task Pide_El_Texto_Con_La_Credencial_De_Mercado_Y_La_Persona_En_El_Token_CA_052_E01()
    {
        using var handler = Answers(HttpStatusCode.OK, """{"mensajes":[{"autor":"cliente","texto":"Gotea la llave"},{"autor":"tecnico","texto":"Paso mañana"}]}""");

        var access = await Port(handler).GetForTechnicianAsync(_conversation, "sub-tecnico", CancellationToken.None);

        access.Should().Be(new ConversationAccess(ConversationAccessStatus.Ok, "cliente: Gotea la llave\ntecnico: Paso mañana"));
        var request = handler.Requests.Single();
        request.Method.Should().Be(HttpMethod.Get);
        request.RequestUri.Should().Be(new Uri($"http://knock-messaging/api/v1/interno/conversaciones/{_conversation}/texto"));
        var token = new JsonWebToken(request.Headers.Authorization!.Parameter);
        token.Issuer.Should().Be("knock-market");
        token.Audiences.Should().Equal("knock-notifications");
        token.GetClaim("permisos").Value.Should().Be("conversacion_texto");
        token.GetClaim("usuarioId").Value.Should().Be("sub-tecnico");
        (token.ValidTo - token.IssuedAt).Should().BeLessThanOrEqualTo(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task El_Texto_Que_Llega_Al_Asistente_Nunca_Pasa_De_4000_Y_Conserva_Lo_Reciente_CA_052_E01()
    {
        var messages = string.Join(',', Enumerable.Range(0, 5).Select(i => $$"""{"autor":"cliente","texto":"{{i}}{{new string('a', 999)}}"}"""));

        using var handler = Answers(HttpStatusCode.OK, $$"""{"mensajes":[{{messages}}]}""");

        var access = await Port(handler).GetForTechnicianAsync(_conversation, "sub", CancellationToken.None);

        access.Transcript.Length.Should().BeLessThanOrEqualTo(AiClient.MaxInputChars);
        access.Transcript.Should().Contain("cliente: 4a").And.NotContain("cliente: 0a");
    }

    [Fact]
    public async Task Conversacion_Ajena_O_Inexistente_Es_403_Y_No_Se_Llama_Al_Proveedor_CA_052_E02()
    {
        var ai = new FakeAi();
        using var handler = Answers(HttpStatusCode.NotFound);
        var service = new AsistenteService(ai, new FakeCuentas(), Port(handler), TimeProvider.System);

        (await service.SummarizeAsync("sub", _conversation, default)).Status.Should().Be(AssistantStatus.Forbidden);
        (await service.DraftQuoteAsync("sub", _conversation, default)).Status.Should().Be(AssistantStatus.Forbidden);
        ai.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "")]
    [InlineData(HttpStatusCode.Forbidden, "")]
    [InlineData(HttpStatusCode.InternalServerError, "")]
    [InlineData(HttpStatusCode.OK, "no es json")]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, """{"mensajes":[{"autor":"sistema","texto":"x"}]}""")]
    [InlineData(HttpStatusCode.OK, """{"mensajes":[{"autor":"cliente"}]}""")]
    public async Task Otro_Estado_O_Cuerpo_Ilegible_Es_503_Y_No_Se_Llama_Al_Proveedor_CA_052_E04(HttpStatusCode status, string body)
    {
        var ai = new FakeAi();
        using var handler = Answers(status, body);
        var service = new AsistenteService(ai, new FakeCuentas(), Port(handler), TimeProvider.System);

        (await service.SummarizeAsync("sub", _conversation, default)).Status.Should().Be(AssistantStatus.AiUnavailable);
        (await service.DraftQuoteAsync("sub", _conversation, default)).Status.Should().Be(AssistantStatus.AiUnavailable);
        ai.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Mensajeria_Caida_Lenta_O_Sin_Configurar_Es_No_Disponible_CA_052_E04()
    {
        AsistenteConversacionesReal.Timeout.Should().Be(TimeSpan.FromSeconds(3));
        using var down = new Handler(_ => throw new HttpRequestException("down"));
        using var slow = new Handler(_ => throw new TaskCanceledException("timeout"));
        using var unconfigured = Answers(HttpStatusCode.OK, """{"mensajes":[]}""");

        foreach (var port in new[] { Port(down), Port(slow), Port(unconfigured, url: false), Port(unconfigured, key: false) })
        {
            (await port.GetForTechnicianAsync(_conversation, "sub", CancellationToken.None)).Status.Should().Be(ConversationAccessStatus.Unavailable);
        }

        unconfigured.Requests.Should().BeEmpty();
    }

    private sealed class FakeMedia(byte[]? photo, bool fails = false) : IMediaApi
    {
        public (Guid File, string Owner, string Use)? Asked { get; private set; }

        public Task<byte[]?> ReadReducedPhotoAsync(Guid fileId, string ownerId, string use, CancellationToken cancellationToken)
        {
            Asked = (fileId, ownerId, use);
            return fails ? throw new IOException("storage") : Task.FromResult(photo);
        }

        public Task<bool> IsReadyAndOwnedByAsync(Guid fileId, string ownerId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> IsReadyOwnedAndUsedForAsync(Guid fileId, string ownerId, string use, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<IReadOnlyList<(Guid FileId, Uri Url, DateTimeOffset ExpiresAt)>> CreateReadLinksAsync(IReadOnlyList<Guid> fileIds, string use, string requesterSub, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("ningún enlace firmado sale del servidor");
    }

    [Fact]
    public async Task La_Foto_Es_La_Version_Reducida_De_Una_Foto_De_Solicitud_Propia_CA_024_03()
    {
        var file = Guid.NewGuid();
        var media = new FakeMedia([1, 2, 3]);

        var bytes = await new AsistenteFotosReal(media, NullLogger<AsistenteFotosReal>.Instance).GetReducedImageAsync(file, "sub", CancellationToken.None);

        bytes.Should().Equal(1, 2, 3);
        media.Asked.Should().Be((file, "sub", "solicitud"));
    }

    [Fact]
    public async Task Foto_No_Permitida_O_Almacen_Caido_Se_Rechaza_CA_024_03()
    {
        foreach (var media in new[] { new FakeMedia(null), new FakeMedia(null, fails: true) })
        {
            (await new AsistenteFotosReal(media, NullLogger<AsistenteFotosReal>.Instance).GetReducedImageAsync(Guid.NewGuid(), "sub", CancellationToken.None)).Should().BeNull();
        }
    }

    private static Type? Registered<TPort>(bool enabled)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Asistente:Habilitado"] = enabled ? "true" : "false" }).Build();
        return new ServiceCollection().AddAssistantModule(configuration).Last(d => d.ServiceType == typeof(TPort)).ImplementationType;
    }

    [Fact]
    public void Los_Adaptadores_Reales_Solo_Se_Registran_Con_El_Asistente_Encendido_CA_052_29_CA_052_E04()
    {
        Registered<IConversacionesAsistente>(enabled: true).Should().Be<AsistenteConversacionesReal>();
        Registered<IConversacionesAsistente>(enabled: false).Should().Be<UnavailableConversaciones>();
        Registered<IAiImageSource>(enabled: true).Should().Be<AsistenteFotosReal>();
        Registered<IAiImageSource>(enabled: false).Should().Be<UnavailableAiImageSource>();
    }
}
