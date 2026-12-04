using System.Net;
using AwesomeAssertions;
using Knock.Market.Api.Common.Bandeja;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Requests;

/// <summary>Spec 022 (enmienda 2026-12-03, CA-B01 y CA-B03): <c>VisitaBloqueada</c> abre el reporte en Identidad y avisa al cliente. Solo datos ficticios.</summary>
public sealed class Spec022EntregaVisitaBloqueadaTests
{
    private static readonly string _key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    [Fact]
    public async Task Abre_El_Reporte_Y_Avisa_Al_Cliente_Solo_Con_Identificadores_CA_022_B01()
    {
        using var handler = new CapturaDeEntregas(HttpStatusCode.Accepted);

        (await Delivery(handler).DeliverAsync(Message(), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Aceptado);

        handler.Sent.Select(s => s.Path).Should().Equal("/api/v1/interno/reportes-visita-bloqueada", "/api/v1/interno/avisos");
        CapturaDeEntregas.Claims(handler.Sent[0].Token).Should().Contain(("aud", "knock-identity")).And.Contain(("permisos", "visita-bloqueada"));
        CapturaDeEntregas.Claims(handler.Sent[1].Token).Should().Contain(("aud", "knock-notifications")).And.Contain(("permisos", "visita_bloqueada"));
        handler.Sent[1].Body.Should().Contain("\"destinatarioId\":\"client-user\"").And.Contain("\"rol\":\"cliente\"").And.NotContain("tech-user").And.NotContain("solicitudId");
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, ResultadoDeEntrega.Reintentable)]
    [InlineData(HttpStatusCode.Forbidden, ResultadoDeEntrega.Rechazado)]
    public async Task Sin_Reporte_No_Hay_Aviso_CA_022_B03(HttpStatusCode answer, object expected)
    {
        using var handler = new CapturaDeEntregas(answer);

        (await Delivery(handler).DeliverAsync(Message(), CancellationToken.None)).Should().Be((ResultadoDeEntrega)expected);

        handler.Sent.Should().ContainSingle().Which.Path.Should().Be("/api/v1/interno/reportes-visita-bloqueada");
    }

    [Fact]
    public async Task Sin_Configuracion_Reintenta_Y_Sin_Datos_Se_Rechaza_CA_022_B03()
    {
        using var handler = new CapturaDeEntregas(HttpStatusCode.Accepted);

        (await Delivery(handler, configured: false).DeliverAsync(Message(), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Reintentable);
        (await Delivery(handler).DeliverAsync(new MensajeReservado("VisitaBloqueada:x", "VisitaBloqueada", [], "lease", 0), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Rechazado);

        handler.Sent.Should().BeEmpty();
    }

    private static MensajeReservado Message() =>
        new($"VisitaBloqueada:{ObjectId.GenerateNewId()}", "VisitaBloqueada", new BsonDocument
        {
            { "visitaId", ObjectId.GenerateNewId().ToString() },
            { "solicitudId", ObjectId.GenerateNewId().ToString() },
            { "clienteId", "client-user" },
            { "tecnicoUsuarioId", "tech-user" },
        }, "lease", 0);

    private static EntregaVisitaBloqueada Delivery(CapturaDeEntregas handler, bool configured = true)
    {
        var settings = new Dictionary<string, string?>();
        if (configured)
        {
            settings["Services:Identity:BaseUrl"] = "http://identity.test";
            settings["Security:InternalTokens:MarketKey"] = _key;
            settings["Services:Messaging:BaseUrl"] = "http://messaging.test";
            settings["Services:Messaging:InternalKey"] = _key;
        }

        return new EntregaVisitaBloqueada(handler, new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), Options.Create(new BandejaOptions()), TimeProvider.System);
    }
}
