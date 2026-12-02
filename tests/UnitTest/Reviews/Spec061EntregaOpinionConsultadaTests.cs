using System.Net;
using AwesomeAssertions;
using Knock.Market.Api.Common.Bandeja;
using Knock.UnitTest.Requests;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Reviews;

/// <summary>Spec 061, enmienda del 2026-12-01 (OPI-02, CA-E03): la entrega de <c>OpinionConsultada</c> a Identidad lleva solo identificadores y ningún aviso a nadie. Solo datos ficticios.</summary>
public sealed class Spec061EntregaOpinionConsultadaTests
{
    private static readonly string _key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    [Fact]
    public async Task Delivers_Only_To_Identity_With_The_Review_Permission_And_Only_Identifiers_CA_061_E03()
    {
        using var handler = new CapturaDeEntregas(HttpStatusCode.Accepted);
        var message = Message();

        (await Delivery(handler).DeliverAsync(message, CancellationToken.None)).Should().Be(ResultadoDeEntrega.Aceptado);

        var sent = handler.Sent.Should().ContainSingle("la consulta se audita y no avisa a nadie").Subject;
        sent.Path.Should().Be("/api/v1/interno/opiniones-moderadas");
        var claims = new JsonWebTokenHandler().ReadJsonWebToken(sent.Token).Claims.Select(c => (c.Type, c.Value)).ToList();
        claims.Should().Contain(("aud", "knock-identity")).And.Contain(("permisos", "opinion-moderada")).And.Contain(("iss", "knock-market"));
        sent.Body.Should().Contain("\"tipo\":\"OpinionConsultada\"").And.Contain("\"accion\":\"consultada\"").And.Contain($"\"eventoId\":\"{message.Id}\"");
        sent.Body.Should().NotContain("texto").And.NotContain("calificacion").And.NotContain("fotos").And.NotContain("motivo").And.NotContain("tecnicoUsuarioId");
    }

    [Fact]
    public async Task Without_Address_Or_Key_Stays_For_Retry_A_Rejection_Is_Final_And_An_Incomplete_Event_Is_Rejected_CA_061_E03()
    {
        using var ok = new CapturaDeEntregas(HttpStatusCode.Accepted);
        using var forbidden = new CapturaDeEntregas(HttpStatusCode.Forbidden);

        (await Delivery(ok, withIdentity: false).DeliverAsync(Message(), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Reintentable);
        (await Delivery(forbidden).DeliverAsync(Message(), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Rechazado);
        (await Delivery(ok).DeliverAsync(new MensajeReservado("OpinionConsultada:x", "OpinionConsultada", new BsonDocument("opinionId", ObjectId.GenerateNewId().ToString()), "lease", 0), CancellationToken.None))
            .Should().Be(ResultadoDeEntrega.Rechazado);

        ok.Sent.Should().BeEmpty();
    }

    private static MensajeReservado Message() =>
        new($"OpinionConsultada:{ObjectId.GenerateNewId()}:{ObjectId.GenerateNewId()}", "OpinionConsultada", new BsonDocument
        {
            { "opinionId", ObjectId.GenerateNewId().ToString() },
            { "tecnicoId", ObjectId.GenerateNewId().ToString() },
            { "accion", "consultada" },
            { "porId", Guid.NewGuid().ToString("D") },
        }, "lease", 0);

    private static EntregaOpinionConsultada Delivery(CapturaDeEntregas handler, bool withIdentity = true)
    {
        var settings = new Dictionary<string, string?>();
        if (withIdentity)
        {
            settings[EntregaOpinionModerada.IdentityBaseUrlConfigurationKey] = "http://identity.test";
            settings[EntregaOpinionModerada.IdentityKeyConfigurationKey] = _key;
        }

        return new EntregaOpinionConsultada(handler, new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), Options.Create(new BandejaOptions()), TimeProvider.System);
    }
}
