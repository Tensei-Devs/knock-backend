using System.Net;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Identity;

/// <summary>
/// Spec 060, enmienda del 2026-12-01 (APE-01, CA-E01 a CA-E03): <c>GET /api/v1/admin/apelaciones</c> lista las apelaciones de suspensión por estado y antigüedad, sin textos ni datos personales, con
/// <c>reports:resolve</c> y el token del panel (doble factor). Host real con MongoDB y Redis; solo datos ficticios; las corre el CI.
/// </summary>
public sealed class Spec060ColaApelacionesTests
{
    private const string _route = "/api/v1/admin/apelaciones";
    private const string _appealText = "Texto privado de la apelación E";
    private const string _reportText = "Texto privado del reporte E";
    private const string _reported = "22222222-2222-4222-8222-222222222222";

    private static Task<IdentityApiFactory> HostAsync() => IdentityApiFactory.CreateAsync(PanelReportKit.HostSettings);

    private static async Task<string> SeedAsync(IdentityApiFactory factory, DateTime presentedAt, string origin = "suspension", string? decision = null, bool samePerson = false, string severity = "critica")
    {
        var id = ObjectId.GenerateNewId();
        var appeal = new BsonDocument { { "texto", _appealText }, { "creadoEn", new BsonDateTime(presentedAt) }, { "origen", origin } };
        if (decision is not null)
        {
            appeal["resuelta"] = new BsonDocument { { "decision", decision }, { "en", new BsonDateTime(presentedAt.AddHours(1)) }, { "por", "persona-del-panel" }, { "mismaPersona", samePerson } };
        }

        await factory.Database.GetCollection<BsonDocument>("reportes").InsertOneAsync(new BsonDocument
        {
            { "_id", id }, { "reportaId", "11111111-1111-4111-8111-111111111111" }, { "reportadoId", _reported }, { "motivo", "mal_servicio" }, { "descripcion", _reportText },
            { "gravedad", severity }, { "estado", decision is null ? "en_apelacion" : "decidido" }, { "decision", new BsonDocument { { "gravedad", severity }, { "decididoPor", "otra-persona" } } },
            { "apelacion", appeal }, { "creadoEn", new BsonDateTime(presentedAt.AddDays(-1)) },
        });
        return id.ToString();
    }

    [Fact]
    public async Task Sin_Filtro_Lista_Solo_Las_Pendientes_De_La_Mas_Antigua_A_La_Mas_Reciente_Sin_Textos_CA_060_E01()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var now = DateTime.UtcNow;
        var newer = await SeedAsync(factory, now.AddHours(-1));
        var older = await SeedAsync(factory, now.AddHours(-5));
        await SeedAsync(factory, now.AddHours(-9), decision: "aceptar");
        await SeedAsync(factory, now.AddHours(-8), origin: "sesion");

        using var response = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route, PanelReportKit.Token(moderator));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var raw = await response.Content.ReadAsStringAsync();
        var items = System.Text.Json.JsonElement.Parse(raw).GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("id").GetString()).Should().Equal(older, newer);
        items.Should().OnlyContain(i => i.GetProperty("estado").GetString() == "pendiente");
        raw.Should().NotContain(_appealText).And.NotContain(_reportText).And.NotContain(_reported);
    }

    [Fact]
    public async Task Los_Filtros_Aceptada_Y_Rechazada_Traen_La_Fecha_De_Resolucion_Y_La_Marca_Misma_Persona_CA_060_E02()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var now = DateTime.UtcNow;
        var accepted = await SeedAsync(factory, now.AddHours(-4), decision: "aceptar", samePerson: true);
        var rejected = await SeedAsync(factory, now.AddHours(-3), decision: "rechazar");
        await SeedAsync(factory, now.AddHours(-2));
        var token = PanelReportKit.Token(moderator);

        using var acceptedResponse = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route + "?estado=aceptada", token);
        using var rejectedResponse = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route + "?estado=rechazada", token);

        var acceptedItem = (await PanelReportKit.JsonAsync(acceptedResponse)).GetProperty("items").EnumerateArray().Single();
        acceptedItem.GetProperty("id").GetString().Should().Be(accepted);
        acceptedItem.GetProperty("estado").GetString().Should().Be("aceptada");
        acceptedItem.GetProperty("mismaPersona").GetBoolean().Should().BeTrue();
        acceptedItem.GetProperty("gravedad").GetString().Should().Be("critica");
        acceptedItem.GetProperty("resueltaEn").GetDateTime().Should().BeCloseTo(now.AddHours(-3), TimeSpan.FromSeconds(2));
        var rejectedItem = (await PanelReportKit.JsonAsync(rejectedResponse)).GetProperty("items").EnumerateArray().Single();
        rejectedItem.GetProperty("id").GetString().Should().Be(rejected);
        rejectedItem.GetProperty("mismaPersona").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task La_Lista_Se_Pagina_Por_Cursor_Sin_Repetir_Ni_Saltar_CA_060_E01()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var ids = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add(await SeedAsync(factory, DateTime.UtcNow.AddHours(-10 + i)));
        }

        var token = PanelReportKit.Token(moderator);
        using var first = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route + "?limite=3", token);
        var firstPage = await PanelReportKit.JsonAsync(first);
        using var second = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route + "?limite=3&cursor=" + Uri.EscapeDataString(firstPage.GetProperty("nextCursor").GetString()!), token);
        var secondPage = await PanelReportKit.JsonAsync(second);

        firstPage.GetProperty("items").GetArrayLength().Should().Be(3);
        secondPage.GetProperty("items").GetArrayLength().Should().Be(2);
        secondPage.TryGetProperty("nextCursor", out _).Should().BeFalse();
        firstPage.GetProperty("items").EnumerateArray().Concat(secondPage.GetProperty("items").EnumerateArray()).Select(i => i.GetProperty("id").GetString()).Should().Equal(ids);
    }

    [Fact]
    public async Task Sin_Reports_Resolve_O_Sin_Sesion_Del_Panel_Responde_403_Y_401_CA_060_E03()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var verifier = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["verificador"]);

        using var forbidden = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route, PanelReportKit.Token(verifier));
        using var anonymous = await client.GetAsync(new Uri(_route, UriKind.Relative));
        using var appToken = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route, GatewayTestSupport.IssueToken(sub: Guid.NewGuid().ToString("D"), key: Convert.FromBase64String(IdentityApiFactory.SigningKeyBase64)));

        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        appToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("?estado=otro-valor-raro", "estado", "otro-valor-raro")]
    [InlineData("?limite=51", "limite", "51")]
    public async Task Un_Filtro_Invalido_Responde_422_Con_El_Campo_Y_Sin_Repetir_El_Valor_CA_060_E03(string query, string field, string value)
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);

        using var response = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route + query, PanelReportKit.Token(moderator));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var raw = await response.Content.ReadAsStringAsync();
        var errors = System.Text.Json.JsonElement.Parse(raw).GetProperty("errors");
        errors.TryGetProperty(field, out _).Should().BeTrue();
        // Se revisan los errores y no el cuerpo entero: el traceId es hexadecimal al azar y puede contener «51».
        errors.GetRawText().Should().NotContain(value);
    }

    [Fact]
    public async Task Un_Cursor_Ilegible_Responde_400_CA_060_E03()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);

        using var response = await PanelReportKit.SendAsync(client, HttpMethod.Get, _route + "?cursor=cursor-ilegible", PanelReportKit.Token(moderator));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
