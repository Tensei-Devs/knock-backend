using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Identity;

/// <summary>
/// Spec 033, enmienda del 2026-12-01 (AUD-01 y AUD-02, CA-E01) y spec 061 (OPI-02, CA-E03): los documentos de <c>panel_auditoria</c> que llegan por la bandeja de Mercado (alta y edición de oficio, ocultar y
/// consultar una opinión) llevan <c>sub</c>, <c>recursoId</c>, <c>evento</c>, <c>fecha</c> y <c>correlationId</c> (el <c>_id</c> es el <c>eventoId</c> del origen), sin celular, tokens ni valores de los campos ni texto de
/// la opinión. MongoDB real; solo datos ficticios; las corre el CI.
/// </summary>
public sealed class Spec033TrazabilidadAuditoriaTests
{
    private const string _tradePath = "/api/v1/interno/cambios-de-oficio";
    private const string _reviewPath = "/api/v1/interno/opiniones-moderadas";
    private static readonly string[] _traceFields = ["sub", "recursoId", "evento", "fecha", "correlationId", "tipo", "resultado", "permiso"];

    private static string Token(string permission) => InternalServiceTokens.Issue("n/a", "n/a", [permission], "knock-market", "knock-identity");

    private static Task<IdentityApiFactory> HostAsync() => IdentityApiFactory.CreateAsync(new Dictionary<string, string?> { ["Security:InternalTokens:MarketKey"] = InternalServiceTokens.KeyBase64 });

    private static async Task<HttpResponseMessage> DeliverAsync(HttpClient client, string path, object body, string permission)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative)) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(permission));
        return await client.SendAsync(request);
    }

    private static Task<List<BsonDocument>> AuditOfAsync(IdentityApiFactory factory, string resourceId) =>
        factory.Database.GetCollection<BsonDocument>("panel_auditoria").Find(Builders<BsonDocument>.Filter.Eq("recursoId", resourceId)).ToListAsync();

    private static void AssertTraceable(BsonDocument entry, string moderator, string eventName, string resourceId, string eventId)
    {
        entry["_id"].AsString.Should().Be(eventId, "el _id del documento es el eventoId del origen");
        entry["sub"].AsString.Should().Be(moderator);
        entry["recursoId"].AsString.Should().Be(resourceId);
        entry["evento"].AsString.Should().Be(eventName);
        entry["fecha"].ToUniversalTime().Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        entry["correlationId"].AsString.Should().NotBeNullOrWhiteSpace();
        entry.Names.Should().Contain(_traceFields);
    }

    [Fact]
    public async Task Un_Oficio_Modificado_Deja_Sub_RecursoId_Evento_Fecha_Y_CorrelationId_Sin_Valores_CA_033_E01()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var trade = $"t{System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000, 9999)}";
        var moderator = Guid.NewGuid().ToString("D");
        var eventId = $"CambioDeOficio:{ObjectId.GenerateNewId()}";

        using var response = await DeliverAsync(client, _tradePath, new { eventoId = eventId, tipo = "CambioDeOficio", oficioClave = trade, accion = "editado", porId = moderator }, "cambio-de-oficio");

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var entry = (await AuditOfAsync(factory, trade)).Should().ContainSingle().Subject;
        AssertTraceable(entry, moderator, "oficio_editado", trade, eventId);
        entry.Names.Should().NotContain(["celular", "token", "nombre", "valores"]);
    }

    [Fact]
    public async Task Ocultar_Y_Consultar_Una_Opinion_Dejan_Un_Documento_Trazable_Sin_Texto_Calificacion_Fotos_Ni_Motivo_CA_033_E01_CA_061_E03()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var review = ObjectId.GenerateNewId().ToString();
        var technician = ObjectId.GenerateNewId().ToString();
        var moderator = Guid.NewGuid().ToString("D");
        var hiddenId = $"OpinionModerada:{review}:1";
        var firstViewId = $"OpinionConsultada:{review}:{ObjectId.GenerateNewId()}";
        var secondViewId = $"OpinionConsultada:{review}:{ObjectId.GenerateNewId()}";

        using var hidden = await DeliverAsync(client, _reviewPath, new { eventoId = hiddenId, tipo = "OpinionModerada", opinionId = review, tecnicoId = technician, accion = "ocultada", porId = moderator }, "opinion-moderada");
        using var firstView = await DeliverAsync(client, _reviewPath, new { eventoId = firstViewId, tipo = "OpinionConsultada", opinionId = review, tecnicoId = technician, accion = "consultada", porId = moderator }, "opinion-moderada");
        using var secondView = await DeliverAsync(client, _reviewPath, new { eventoId = secondViewId, tipo = "OpinionConsultada", opinionId = review, tecnicoId = technician, accion = "consultada", porId = moderator }, "opinion-moderada");
        using var repeated = await DeliverAsync(client, _reviewPath, new { eventoId = firstViewId, tipo = "OpinionConsultada", opinionId = review, tecnicoId = technician, accion = "consultada", porId = moderator }, "opinion-moderada");

        new[] { hidden, firstView, secondView, repeated }.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Accepted);
        var entries = await AuditOfAsync(factory, review);
        entries.Should().HaveCount(3, "dos consultas y una ocultación; el evento repetido no escribe otro");
        AssertTraceable(entries.Single(e => e["_id"] == hiddenId), moderator, "opinion_ocultada", review, hiddenId);
        AssertTraceable(entries.Single(e => e["_id"] == firstViewId), moderator, "opinion_consultada", review, firstViewId);
        AssertTraceable(entries.Single(e => e["_id"] == secondViewId), moderator, "opinion_consultada", review, secondViewId);
        entries.Select(e => e.ToJson()).Should().NotContain(json => json.Contains("texto") || json.Contains("calificacion") || json.Contains("fotos") || json.Contains("motivo"));
    }

    [Fact]
    public async Task Una_Consulta_Con_Accion_De_Moderacion_O_Una_Moderacion_Con_Accion_De_Consulta_Se_Rechaza_CA_061_E03()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var review = ObjectId.GenerateNewId().ToString();
        var technician = ObjectId.GenerateNewId().ToString();

        using var viewAsHide = await DeliverAsync(client, _reviewPath, new { eventoId = "OpinionConsultada:a", tipo = "OpinionConsultada", opinionId = review, tecnicoId = technician, accion = "ocultada", porId = "p1" }, "opinion-moderada");
        using var hideAsView = await DeliverAsync(client, _reviewPath, new { eventoId = "OpinionModerada:b", tipo = "OpinionModerada", opinionId = review, tecnicoId = technician, accion = "consultada", porId = "p1" }, "opinion-moderada");
        using var extra = await DeliverAsync(client, _reviewPath, new { eventoId = "OpinionConsultada:c", tipo = "OpinionConsultada", opinionId = review, tecnicoId = technician, accion = "consultada", porId = "p1", texto = "valor de mas" }, "opinion-moderada");

        new[] { viewAsHide, hideAsView, extra }.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        (await AuditOfAsync(factory, review)).Should().BeEmpty();
    }
}
