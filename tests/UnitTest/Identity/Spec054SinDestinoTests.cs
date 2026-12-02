using System.Net;
using AwesomeAssertions;
using Knock.Contracts.Safety;
using Knock.Identity.Api.Hosting.Procesos.Outbox;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>
/// Spec 054, enmienda 2026-11-29 (CA-27), parte de Identidad: la lista <c>TiposConEntrega</c> coincide con lo que la entrega HTTP atiende de verdad, y un tipo de
/// <c>TiposSinDestino</c> no tiene entrega (no sale ninguna llamada). Sin red: un manejador de mentira que responde 202.
/// </summary>
public sealed class Spec054SinDestinoTests
{
    private static readonly string _key = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)(i + 3)).ToArray());

    public static TheoryData<string, string, string[]> WithDelivery => new()
    {
        { BlockCreated.EventType, "market", [] },
        { BlockRemoved.EventType, "messaging", [] },
        { "CuentaSuspendida", "market", ["usuarioId"] },
        { "CuentaReactivada", "market", ["usuarioId"] },
        { "CuentaEliminada", "market", ["sub"] },
        { "TecnicoOcultado", "market", ["usuarioId", "reporteId"] },
        { "ReporteDecidido", "messaging", ["usuarioId", "reporteId"] },
        { "exportacion_lista", "messaging", ["usuarioId", "recurso"] },
        { "sesion_revocada", "messaging", ["sid"] },
        { "recuperacion_solicitada", "messaging", ["usuarioId", "recurso"] },
        { "ApelacionResuelta", "identity", ["reporteId"] },
    };

    [Theory]
    [MemberData(nameof(WithDelivery))]
    public async Task Each_Type_With_Delivery_Is_Accepted_By_The_Http_Delivery_CA_054_27(string type, string destination, string[] fields)
    {
        using var handler = new AcceptingHandler();

        var result = await Delivery(handler).DeliverAsync(Reserved(type, destination, fields), CancellationToken.None);

        result.Should().Be(ResultadoDeEntrega.Aceptado);
        EntregaInternaHttp.TiposConEntrega.Should().Contain(type);
        handler.Calls.Should().Be(type == "ApelacionResuelta" ? 0 : 1, "ApelacionResuelta se cierra sin destino externo (spec 060, R-10)");
    }

    [Fact]
    public void The_Delivery_List_Has_Exactly_The_Types_Tested_Above_CA_054_27()
    {
        EntregaInternaHttp.TiposConEntrega.Should().BeEquivalentTo(WithDelivery.Select(row => (string)row[0]));
        EntregaInternaHttp.TiposConEntrega.Should().OnlyHaveUniqueItems();
        OutboxReglas.TiposSinDestino.Should().BeEquivalentTo("VerificacionSinRevisarAlertada", "FotosDeVerificacionBorradas");
        OutboxReglas.TiposSinDestino.Should().AllSatisfy(type => OutboxReglas.Tipos.Should().Contain(type));
    }

    [Theory]
    [InlineData("VerificacionSinRevisarAlertada", "identity")]
    [InlineData("FotosDeVerificacionBorradas", "messaging")]
    public async Task A_No_Destination_Type_Has_No_Http_Delivery_CA_054_27(string type, string destination)
    {
        using var handler = new AcceptingHandler();

        var result = await Delivery(handler).DeliverAsync(Reserved(type, destination, ["verificacionId", "usuarioId", "razon"]), CancellationToken.None);

        result.Should().NotBe(ResultadoDeEntrega.Aceptado);
        handler.Calls.Should().Be(0);
    }

    private static OutboxReservado Reserved(string type, string destination, string[] fields)
    {
        var payload = new BsonDocument { ["eventoId"] = "evento-ficticio" };
        foreach (var field in fields)
        {
            payload[field] = field + "-ficticio";
        }

        return new OutboxReservado($"{type}:1:1", type, destination, payload, "reserva", 0);
    }

    private static EntregaInternaHttp Delivery(AcceptingHandler handler) =>
        new(new SingleClientFactory(handler), Options.Create(new EntregaInternaOptions
        {
            Market = new DestinoInterno { BaseUrl = "http://market.invalid", InternalKey = _key },
            Messaging = new DestinoInterno { BaseUrl = "http://messaging.invalid", InternalKey = _key },
        }), TimeProvider.System);

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class AcceptingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted));
        }
    }
}
