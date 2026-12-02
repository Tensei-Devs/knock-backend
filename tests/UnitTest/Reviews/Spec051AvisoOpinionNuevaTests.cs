extern alias messaging;
using System.Net;
using AwesomeAssertions;
using Knock.Market.Api.Common.Bandeja;
using Knock.UnitTest.Requests;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using MongoDB.Bson;
using Xunit;
using AvisoCatalog = messaging::Knock.Messaging.Api.Modules.Avisos.Domain.AvisoCatalog;
using AvisoRules = messaging::Knock.Messaging.Api.Modules.Avisos.Domain.AvisoRules;
using NoticeRules = messaging::Knock.Messaging.Api.Modules.Notices.Domain.NoticeRules;

namespace Knock.UnitTest.Reviews;

/// <summary>Spec 051, enmienda del 2026-12-01 (AVI-01 a AVI-03): aviso <c>opinion_nueva</c> de texto fijo al técnico cuando recibe una opinión. Solo datos ficticios.</summary>
public sealed class Spec051AvisoOpinionNuevaTests
{
    private static readonly string _key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    [Fact]
    public async Task Delivers_Only_To_The_Technician_Of_The_Review_With_Only_Identifiers_CA_051_E01()
    {
        using var handler = new CapturaDeEntregas(HttpStatusCode.Accepted);
        var message = Message();

        (await Delivery(handler).DeliverAsync(message, CancellationToken.None)).Should().Be(ResultadoDeEntrega.Aceptado);

        var sent = handler.Sent.Should().ContainSingle("solo el técnico recibe aviso").Subject;
        sent.Path.Should().Be("/api/v1/interno/avisos");
        var claims = new JsonWebTokenHandler().ReadJsonWebToken(sent.Token).Claims.Select(c => (c.Type, c.Value)).ToList();
        claims.Should().Contain(("aud", "knock-notifications")).And.Contain(("permisos", "opinion_nueva")).And.Contain(("iss", "knock-market"));
        sent.Body.Should().Contain("\"tipo\":\"opinion_nueva\"").And.Contain("\"rol\":\"tecnico\"").And.Contain("\"destinatarioId\":\"tech-user\"").And.Contain($"\"eventoId\":\"{message.Id}\"");
        sent.Body.Should().NotContain("client-user");
    }

    [Fact]
    public async Task Event_Id_Travels_As_The_Idempotency_Key_So_A_Second_Delivery_Is_The_Same_Notice_CA_051_E02()
    {
        using var handler = new CapturaDeEntregas(HttpStatusCode.Accepted);
        var message = Message();

        await Delivery(handler).DeliverAsync(message, CancellationToken.None);
        await Delivery(handler).DeliverAsync(message, CancellationToken.None);

        handler.Sent.Should().HaveCount(2).And.OnlyContain(s => s.Body.Contains($"\"eventoId\":\"{message.Id}\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Message_Carries_No_Rating_Text_Photos_Or_Author_And_The_Fixed_Text_Has_None_Either_CA_051_E03()
    {
        using var handler = new CapturaDeEntregas(HttpStatusCode.Accepted);

        await Delivery(handler).DeliverAsync(Message(), CancellationToken.None);

        handler.Sent.Single().Body.Should().NotContain("calificacion").And.NotContain("comentario").And.NotContain("fotos").And.NotContain("texto").And.NotContain("clienteId");
        var template = AvisoCatalog.Find(AvisoRules.ReviewCreatedEvent)!;
        template.Text.Should().Be("Recibiste una opinión nueva");
        template.Text.Should().NotMatchRegex("[0-9]").And.NotContainEquivalentOf("estrella");
    }

    [Fact]
    public void Notice_Belongs_To_The_Visits_Category_So_The_Preference_Rule_Of_Spec_044_Applies_CA_051_E04()
    {
        AvisoRules.TryGetType("opinion_nueva", out var category).Should().BeTrue();
        category.Should().Be("visitas");
        NoticeRules.CanBeTurnedOff(category).Should().BeTrue();
        NoticeRules.Effective(category, new Dictionary<string, bool> { ["visitas"] = false }).Should().BeFalse("la persona apagó la categoría");
        NoticeRules.Effective(category, null).Should().BeTrue();
    }

    [Fact]
    public async Task Without_Address_Or_Key_Stays_For_Retry_And_An_Event_Without_Technician_Is_Rejected_CA_051_E01()
    {
        using var ok = new CapturaDeEntregas(HttpStatusCode.Accepted);

        (await Delivery(ok, withMessaging: false).DeliverAsync(Message(), CancellationToken.None)).Should().Be(ResultadoDeEntrega.Reintentable);
        (await Delivery(ok).DeliverAsync(new MensajeReservado("OpinionCreada:x", "OpinionCreada", new BsonDocument("visitaId", ObjectId.GenerateNewId().ToString()), "lease", 0), CancellationToken.None))
            .Should().Be(ResultadoDeEntrega.Rechazado);

        ok.Sent.Should().BeEmpty();
    }

    private static MensajeReservado Message() =>
        new($"OpinionCreada:{ObjectId.GenerateNewId()}", "OpinionCreada", new BsonDocument
        {
            { "visitaId", ObjectId.GenerateNewId().ToString() },
            { "tecnicoId", ObjectId.GenerateNewId().ToString() },
            { "tecnicoUsuarioId", "tech-user" },
        }, "lease", 0);

    private static EntregaOpinionNueva Delivery(CapturaDeEntregas handler, bool withMessaging = true)
    {
        var settings = new Dictionary<string, string?>();
        if (withMessaging)
        {
            settings["Services:Messaging:BaseUrl"] = "http://messaging.test";
            settings["Services:Messaging:InternalKey"] = _key;
        }

        return new EntregaOpinionNueva(handler, new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), Options.Create(new BandejaOptions()), TimeProvider.System);
    }
}
