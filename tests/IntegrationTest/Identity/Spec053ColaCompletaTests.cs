extern alias IdentityApi;

using System.Net;
using AwesomeAssertions;
using IdentityApi::Knock.Identity.Api.Modules.Moderation.Dtos;
using IdentityApi::Knock.Identity.Api.Modules.Moderation.Services;
using Knock.IntegrationTest.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Identity;

/// <summary>
/// Spec 053, enmienda del 2026-12-01 (PAN-01 a PAN-04, CA-E01 a CA-E05): la cola de reportes trae <c>referencia</c> y <c>apelacion</c>, el detalle <c>GET /api/v1/admin/reportes/{id}</c> trae el texto de la
/// apelación y la evidencia, deja <c>reporte_consultado</c> y un reporte de una respuesta del asistente se decide sin efecto sobre cuentas. Rutas reales con el token del panel, MongoDB y Redis reales.
/// Solo datos ficticios; las corre el CI.
/// </summary>
public sealed class Spec053ColaCompletaTests
{
    private const string _reporter = "11111111-1111-4111-8111-111111111111";
    private const string _reported = "22222222-2222-4222-8222-222222222222";
    private const string _reportText = "Texto privado del reporte E";
    private const string _appealText = "Texto privado de la apelación E";

    private static Task<IdentityApiFactory> HostAsync(Action<IServiceCollection>? configure = null) => IdentityApiFactory.CreateAsync(PanelReportKit.HostSettings, configure);

    private static async Task<string> SeedAsync(IdentityApiFactory factory, BsonDocument? reference = null, BsonDocument? appeal = null, string[]? evidence = null, string? reported = _reported)
    {
        var id = ObjectId.GenerateNewId();
        var document = new BsonDocument
        {
            { "_id", id }, { "reportaId", _reporter }, { "motivo", "mal_servicio" }, { "descripcion", _reportText },
            { "evidencia", new BsonArray(evidence ?? []) }, { "estado", appeal is null ? "abierto" : "en_apelacion" }, { "creadoEn", new BsonDateTime(DateTime.UtcNow) },
        };
        if (reported is not null)
        {
            document["reportadoId"] = reported;
        }

        if (reference is not null)
        {
            document["referencia"] = reference;
        }

        if (appeal is not null)
        {
            document["apelacion"] = appeal;
        }

        await factory.Database.GetCollection<BsonDocument>("reportes").InsertOneAsync(document);
        return id.ToString();
    }

    private static Task<List<BsonDocument>> ConsultedAsync(IdentityApiFactory factory) =>
        factory.Database.GetCollection<BsonDocument>("panel_auditoria").Find(new BsonDocument("evento", "reporte_consultado")).ToListAsync();

    [Fact]
    public async Task La_Cola_Trae_La_Referencia_A_Una_Opinion_Y_Ningun_Dato_Personal_CA_053_E01()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var reviewId = ObjectId.GenerateNewId().ToString();
        var withReference = await SeedAsync(factory, new BsonDocument { { "tipo", "opinion" }, { "id", reviewId } });
        var withoutReference = await SeedAsync(factory);

        using var response = await PanelReportKit.SendAsync(client, HttpMethod.Get, "/api/v1/admin/reportes", PanelReportKit.Token(moderator));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var raw = await response.Content.ReadAsStringAsync();
        var items = System.Text.Json.JsonElement.Parse(raw).GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);
        var reference = items[withReference].GetProperty("referencia");
        reference.GetProperty("tipo").GetString().Should().Be("opinion");
        reference.GetProperty("id").GetString().Should().Be(reviewId);
        items[withoutReference].GetProperty("referencia").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        items[withoutReference].GetProperty("apelacion").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        raw.Should().NotContain(_reporter).And.NotContain(_reported);
    }

    [Fact]
    public async Task La_Cola_Trae_La_Apelacion_Con_Origen_Estado_Y_Fecha_Pero_Sin_Su_Texto_CA_053_E01()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var presented = DateTime.UtcNow.AddHours(-2);
        var id = await SeedAsync(factory, appeal: new BsonDocument { { "texto", _appealText }, { "creadoEn", new BsonDateTime(presented) }, { "origen", "sesion" } });

        using var response = await PanelReportKit.SendAsync(client, HttpMethod.Get, "/api/v1/admin/reportes", PanelReportKit.Token(moderator));

        var raw = await response.Content.ReadAsStringAsync();
        var appeal = System.Text.Json.JsonElement.Parse(raw).GetProperty("items").EnumerateArray().Single(i => i.GetProperty("id").GetString() == id).GetProperty("apelacion");
        appeal.GetProperty("origen").GetString().Should().Be("sesion");
        appeal.GetProperty("estado").GetString().Should().Be("pendiente");
        appeal.GetProperty("presentadaEn").GetDateTime().Should().BeCloseTo(presented, TimeSpan.FromSeconds(2));
        raw.Should().NotContain(_appealText, "el texto de la apelación solo va en el detalle");
    }

    [Fact]
    public async Task El_Detalle_Con_Reports_Resolve_Trae_El_Texto_De_La_Apelacion_Y_Deja_Auditoria_Sin_Textos_CA_053_E02()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var id = await SeedAsync(factory, appeal: new BsonDocument { { "texto", _appealText }, { "creadoEn", new BsonDateTime(DateTime.UtcNow) }, { "origen", "sesion" } });

        using var response = await PanelReportKit.SendAsync(client, HttpMethod.Get, $"/api/v1/admin/reportes/{id}", PanelReportKit.Token(moderator));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var json = await PanelReportKit.JsonAsync(response);
        json.GetProperty("apelacion").GetProperty("texto").GetString().Should().Be(_appealText);
        json.GetProperty("descripcion").GetString().Should().Be(_reportText);
        var audit = (await ConsultedAsync(factory)).Should().ContainSingle().Subject;
        audit["sub"].AsString.Should().Be(moderator);
        audit["recursoId"].AsString.Should().Be(id);
        audit["permiso"].AsString.Should().Be("reports:resolve");
        audit.ToJson().Should().NotContain(_appealText).And.NotContain(_reportText);
    }

    [Fact]
    public async Task Sin_Reports_Resolve_El_Detalle_Responde_403_Y_No_Deja_Auditoria_CA_053_E03()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var verifier = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["verificador"]);
        var id = await SeedAsync(factory);

        using var forbidden = await PanelReportKit.SendAsync(client, HttpMethod.Get, $"/api/v1/admin/reportes/{id}", PanelReportKit.Token(verifier));
        using var anonymous = await client.GetAsync(new Uri($"/api/v1/admin/reportes/{id}", UriKind.Relative));

        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ConsultedAsync(factory)).Should().BeEmpty();
    }

    [Fact]
    public async Task Un_Identificador_Mal_Formado_Responde_400_Y_Uno_Inexistente_404_Sin_Auditoria_CA_053_E03()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var token = PanelReportKit.Token(moderator);

        using var malformed = await PanelReportKit.SendAsync(client, HttpMethod.Get, "/api/v1/admin/reportes/no-es-un-id", token);
        using var missing = await PanelReportKit.SendAsync(client, HttpMethod.Get, $"/api/v1/admin/reportes/{ObjectId.GenerateNewId()}", token);

        malformed.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await PanelReportKit.JsonAsync(missing)).GetProperty("code").GetString().Should().Be("report_not_found");
        (await ConsultedAsync(factory)).Should().BeEmpty();
    }

    [Fact]
    public async Task Cada_Imagen_De_La_Evidencia_Trae_Url_Y_VenceEn_CA_053_E04()
    {
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(5);
        await using var factory = await HostAsync(services =>
        {
            services.RemoveAll<IReportEvidenceLinks>();
            services.AddSingleton<IReportEvidenceLinks>(new EvidenceLinks(expiresAt));
        });
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var first = ObjectId.GenerateNewId().ToString();
        var second = ObjectId.GenerateNewId().ToString();
        var id = await SeedAsync(factory, evidence: [first, second]);

        using var response = await PanelReportKit.SendAsync(client, HttpMethod.Get, $"/api/v1/admin/reportes/{id}", PanelReportKit.Token(moderator));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var evidence = (await PanelReportKit.JsonAsync(response)).GetProperty("evidencia").EnumerateArray().ToList();
        evidence.Should().HaveCount(2);
        evidence.Select(e => e.GetProperty("url").GetString()).Should().Equal($"https://evidencia.test/{first}", $"https://evidencia.test/{second}");
        evidence.Should().OnlyContain(e => e.GetProperty("venceEn").GetDateTimeOffset() > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Los_Registros_No_Contienen_El_Texto_Del_Reporte_Ni_El_De_La_Apelacion_CA_053_E05()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var id = await SeedAsync(factory, appeal: new BsonDocument { { "texto", _appealText }, { "creadoEn", new BsonDateTime(DateTime.UtcNow) }, { "origen", "suspension" } });

        var logs = await ConsoleCapture.RunAsync(async () =>
        {
            using var response = await PanelReportKit.SendAsync(client, HttpMethod.Get, $"/api/v1/admin/reportes/{id}", PanelReportKit.Token(moderator));
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        });

        logs.Should().NotBeNullOrWhiteSpace();
        logs.Should().NotContain(_appealText).And.NotContain(_reportText);
    }

    [Fact]
    public async Task Un_Reporte_De_Una_Respuesta_Del_Asistente_Se_Decide_Sin_Efecto_Sobre_Cuentas_Y_Solo_Avisa_A_Quien_Reporto_PAN_04()
    {
        await using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(factory.Services, ["moderador"]);
        var reporter = await PanelReportKit.SeedAccountAsync(factory.Users, technician: false, name: "Demo Quien Reporta");
        var id = ObjectId.GenerateNewId();
        await factory.Database.GetCollection<BsonDocument>("reportes").InsertOneAsync(new BsonDocument
        {
            { "_id", id }, { "reportaId", reporter.Sub }, { "motivo", "ofensiva" }, { "descripcion", string.Empty }, { "evidencia", new BsonArray() }, { "estado", "abierto" },
            { "referencia", new BsonDocument { { "tipo", "respuesta_asistente" }, { "texto", "Respuesta ficticia" }, { "funcion", "resumen" } } }, { "creadoEn", new BsonDateTime(DateTime.UtcNow) },
        });

        using var detail = await PanelReportKit.SendAsync(client, HttpMethod.Get, $"/api/v1/admin/reportes/{id}", PanelReportKit.Token(moderator));
        using var decision = await PanelReportKit.DecideAsync(client, PanelReportKit.Token(moderator), id.ToString(), new { gravedad = "critica", motivo = "Revisado por el equipo de prueba" });

        var reference = (await PanelReportKit.JsonAsync(detail)).GetProperty("referencia");
        reference.GetProperty("tipo").GetString().Should().Be("respuesta_asistente");
        reference.GetProperty("texto").GetString().Should().Be("Respuesta ficticia");
        reference.GetProperty("funcion").GetString().Should().Be("resumen");
        decision.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await PanelReportKit.JsonAsync(decision);
        result.GetProperty("estado").GetString().Should().Be("decidido");
        result.GetProperty("gravedad").GetString().Should().Be("critica");
        result.GetProperty("respuesta").GetString().Should().Be("sin_efecto");
        var stored = await factory.Database.GetCollection<BsonDocument>("reportes").Find(new BsonDocument("_id", id)).SingleAsync();
        stored["decision"].AsBsonDocument["respuesta"].AsString.Should().Be("sin_efecto");
        var events = await factory.Database.GetCollection<BsonDocument>("outbox").Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
        events.Should().ContainSingle(e => e["tipo"] == "ReporteDecidido").Which["carga"].AsBsonDocument["usuarioId"].AsString.Should().Be(reporter.Sub);
        events.Should().NotContain(e => e["tipo"] == "TecnicoOcultado", "no hay persona a la que ocultar");
        (await factory.Users.Find(new BsonDocument("sub", reporter.Sub)).SingleAsync())["estado"].AsString.Should().Be("activa");
    }

    /// <summary>Enlaces de evidencia de mentira: una dirección ficticia por imagen que vence en el momento dado.</summary>
    private sealed class EvidenceLinks(DateTimeOffset expiresAt) : IReportEvidenceLinks
    {
        public Task<IReadOnlyList<ReportEvidenceLink>> CreateAsync(IReadOnlyList<string> evidenceIds, string requesterSub, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ReportEvidenceLink>>([.. evidenceIds.Select(id => new ReportEvidenceLink($"https://evidencia.test/{id}", expiresAt))]);
    }
}
