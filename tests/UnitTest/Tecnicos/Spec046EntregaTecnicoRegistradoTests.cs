using System.Net;
using AwesomeAssertions;
using Knock.Market.Api.Common.Bandeja;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Tecnicos;

/// <summary>Spec 046 (R-39): entrega de <c>TecnicoRegistrado</c> de la bandeja de salida a Identidad, que marca la cuenta como técnica. Solo datos ficticios.</summary>
public sealed class Spec046EntregaTecnicoRegistradoTests
{
    private static readonly string _key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    private static MensajeReservado Message(bool complete = true) =>
        new("TecnicoRegistrado:sub-1", "TecnicoRegistrado", complete ? new BsonDocument { { "usuarioId", "sub-1" } } : [], "lease", 0);

    private static EntregaTecnicoRegistrado Delivery(Capture handler, bool configured = true)
    {
        var settings = configured
            ? new Dictionary<string, string?> { ["Services:Identity:BaseUrl"] = "http://identity.test", ["Security:InternalTokens:MarketKey"] = _key }
            : [];
        return new EntregaTecnicoRegistrado(new Factory(handler), new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), Options.Create(new BandejaOptions()), TimeProvider.System);
    }

    [Fact]
    public async Task Entrega_A_Identidad_Solo_El_Identificador_Con_Su_Permiso_CA_046_78()
    {
        using var handler = new Capture(HttpStatusCode.Accepted);

        (await Delivery(handler).DeliverAsync(Message(), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Aceptado);

        var sent = handler.Sent.Should().ContainSingle().Subject;
        sent.Path.Should().Be("/api/v1/interno/tecnicos-registrados");
        BsonDocument.Parse(sent.Body).Names.Should().BeEquivalentTo("eventoId", "tipo", "usuarioId");
        var token = new JsonWebTokenHandler().ReadJsonWebToken(sent.Token);
        token.Audiences.Should().ContainSingle().Which.Should().Be("knock-identity");
        token.Issuer.Should().Be("knock-market");
        token.Claims.Where(c => c.Type == "permisos").Select(c => c.Value).Should().BeEquivalentTo("tecnico-registrado");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.UnprocessableEntity, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    [InlineData(HttpStatusCode.TooManyRequests, false)]
    public async Task Respuestas_Se_Traducen_A_Rechazo_O_Reintento_CA_046_78(HttpStatusCode answer, bool rejected)
    {
        using var handler = new Capture(answer);

        (await Delivery(handler).DeliverAsync(Message(), CancellationToken.None)).Should().Be(rejected ? ResultadoDeEntrega.Rechazado : ResultadoDeEntrega.Reintentable);
    }

    [Fact]
    public async Task Sin_Direccion_O_Clave_Queda_Para_Reintento_Y_Un_Mensaje_Incompleto_Se_Rechaza_CA_046_78()
    {
        using var handler = new Capture(HttpStatusCode.Accepted);

        (await Delivery(handler, configured: false).DeliverAsync(Message(), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Reintentable);
        (await Delivery(handler).DeliverAsync(Message(complete: false), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Rechazado);
        handler.Sent.Should().BeEmpty();
    }

    private sealed record Posted(string Path, string Body, string Token);

    private sealed class Capture(HttpStatusCode answer) : HttpMessageHandler
    {
        public List<Posted> Sent { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Sent.Add(new Posted(request.RequestUri!.AbsolutePath, body, request.Headers.Authorization!.Parameter!));
            return new HttpResponseMessage(answer);
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://identity.test") };
    }
}
