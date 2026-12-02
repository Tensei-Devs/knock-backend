extern alias MarketApi;

using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using AwesomeAssertions;
using Knock.IntegrationTest.Catalog;
using Knock.IntegrationTest.Requests;
using MarketApi::Knock.Market.Api.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Reviews;

/// <summary>
/// Spec 061, enmienda del 2026-12-01 (OPI-01 y OPI-02, CA-E01 a CA-E03): <c>GET /api/v1/admin/opiniones/{id}</c> devuelve el detalle de la opinión, incluida la oculta, sin quien la escribió, y cada consulta
/// escribe <c>OpinionConsultada</c> en la bandeja sin ningún dato de la opinión. MongoDB real y puerta de permisos reemplazada. Solo datos ficticios; corre en CI.
/// </summary>
public sealed class Spec061DetalleOpinionTests
{
    private const string _comment = "Comentario privado de la opinión E";
    private const string _reason = "Lenguaje ofensivo hacia el cliente";
    private static readonly byte[] _panelKey = RandomNumberGenerator.GetBytes(32);

    private static async Task<HttpResponseMessage> GetAsync(Spec020Host host, string reviewId, string? bearer)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/api/v1/admin/opiniones/{reviewId}", UriKind.Relative));
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        return await host.Client.SendAsync(request);
    }

    private static async Task<(ConfirmedVisit Visit, ObjectId ReviewId)> ReviewedAsync(Spec020Host host, int stars = 2)
    {
        var visit = await host.ConfirmedVisitAsync();
        await host.SetVisitAsync(visit.VisitId, Builders<BsonDocument>.Update.Set("estado", "terminada").Set("terminadaEn", DateTime.UtcNow.AddDays(-1)));
        await host.Database.GetCollection<BsonDocument>("solicitudes").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", visit.RequestId), Builders<BsonDocument>.Update.Set("estado", "terminada"));
        using var created = await host.SendAsync(HttpMethod.Post, $"/api/v1/visitas/{visit.VisitId}/opinion", host.ClientSub, new { calificacion = stars, comentario = _comment });
        return (visit, ObjectId.Parse((await Spec020Host.ReadAsync(created)).GetProperty("id").GetString()!));
    }

    private static Task<List<BsonDocument>> ViewedEventsAsync(Spec020Host host) =>
        host.Database.GetCollection<BsonDocument>("outbox").Find(Builders<BsonDocument>.Filter.Eq("tipo", "OpinionConsultada")).ToListAsync();

    [Fact]
    public async Task El_Detalle_De_Una_Opinion_Oculta_Trae_Motivo_Y_Texto_Y_Nada_De_Quien_La_Escribio_CA_061_E01()
    {
        var (host, _) = await PanelTestHost.StartAsync(_panelKey);
        await using var scope = host;
        var (visit, reviewId) = await ReviewedAsync(host);
        var token = PanelTestHost.Token(_panelKey);
        using var hide = await host.Client.SendAsync(new HttpRequestMessage(HttpMethod.Post, new Uri($"/api/v1/admin/opiniones/{reviewId}/ocultar", UriKind.Relative))
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { motivo = _reason }),
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) },
        });
        hide.StatusCode.Should().Be(HttpStatusCode.OK);

        using var response = await GetAsync(host, reviewId.ToString(), token);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var raw = await response.Content.ReadAsStringAsync();
        var json = System.Text.Json.JsonElement.Parse(raw);
        json.GetProperty("id").GetString().Should().Be(reviewId.ToString());
        json.GetProperty("tecnicoId").GetString().Should().Be(visit.Technician.Id.ToString());
        json.GetProperty("calificacion").GetInt32().Should().Be(2);
        json.GetProperty("texto").GetString().Should().Be(_comment);
        json.GetProperty("oculta").GetBoolean().Should().BeTrue();
        json.GetProperty("ocultaMotivo").GetString().Should().Be(_reason);
        json.GetProperty("ocultaEn").GetDateTime().Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        json.GetProperty("fotos").GetArrayLength().Should().Be(0);
        raw.Should().NotContain(host.ClientSub).And.NotContain("clienteId").And.NotContain("nombre");
    }

    [Fact]
    public async Task Sin_El_Permiso_Responde_403_Una_Opinion_Inexistente_404_Y_Un_Id_Mal_Formado_400_CA_061_E02()
    {
        var (host, gate) = await PanelTestHost.StartAsync(_panelKey);
        await using var scope = host;
        var (_, reviewId) = await ReviewedAsync(host);
        var token = PanelTestHost.Token(_panelKey);

        using var missing = await GetAsync(host, ObjectId.GenerateNewId().ToString(), token);
        using var malformed = await GetAsync(host, "no-es-un-id", token);
        gate.Decision = PanelDecision.Denied;
        using var forbidden = await GetAsync(host, reviewId.ToString(), token);

        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Spec020Host.ReadAsync(missing)).GetProperty("code").GetString().Should().Be("review_not_found");
        malformed.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        gate.LastPermission.Should().Be("reviews:moderate");
        (await ViewedEventsAsync(host)).Should().BeEmpty("solo una consulta que se entrega deja evento");
    }

    [Fact]
    public async Task Dos_Consultas_Escriben_Dos_Eventos_Pendientes_Sin_Texto_Calificacion_Fotos_Ni_Motivo_CA_061_E03()
    {
        var (host, _) = await PanelTestHost.StartAsync(_panelKey);
        await using var scope = host;
        var (visit, reviewId) = await ReviewedAsync(host);
        var token = PanelTestHost.Token(_panelKey);

        using var first = await GetAsync(host, reviewId.ToString(), token);
        using var second = await GetAsync(host, reviewId.ToString(), token);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        var events = await ViewedEventsAsync(host);
        events.Should().HaveCount(2);
        events.Select(e => e["_id"].AsString).Should().OnlyHaveUniqueItems("cada consulta tiene su propio eventoId");
        events.Should().OnlyContain(e => e["estado"].AsString == "pendiente");
        foreach (var e in events)
        {
            var data = e["datos"].AsBsonDocument;
            data.Names.Should().BeEquivalentTo("opinionId", "tecnicoId", "accion", "porId");
            data["opinionId"].AsString.Should().Be(reviewId.ToString());
            data["tecnicoId"].AsString.Should().Be(visit.Technician.Id.ToString());
            data["accion"].AsString.Should().Be("consultada");
            e.ToJson().Should().NotContain(_comment).And.NotContain(_reason);
        }
    }
}
