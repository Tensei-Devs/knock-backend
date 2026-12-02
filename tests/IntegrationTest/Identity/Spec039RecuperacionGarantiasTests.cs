extern alias IdentityApi;

using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using AwesomeAssertions;
using IdentityApi::Knock.Identity.Api.Modules.Moderation.Services;
using Knock.IntegrationTest.Support;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;
using static Knock.IntegrationTest.Support.PanelReportKit;

namespace Knock.IntegrationTest.Identity;

/// <summary>
/// Spec 039, enmienda del 2026-12-01 (SEL-01 y SEL-03, CA-E01, CA-E03, CA-E04, CA-E04a, CA-E04b y CA-E05) con la spec 053: con actividad reciente la aprobación espera 24 horas (<c>aprobada_en_espera</c>) y la ejecuta
/// la tarea; el titular rechaza el caso con <c>POST /api/v1/me/recuperaciones/{id}/rechazo</c>; el panel ve «actividad reciente» y la verificación de la persona técnica sin fotos. MongoDB y Redis reales; solo datos
/// ficticios; las corre el CI.
/// </summary>
public sealed class Spec039RecuperacionGarantiasTests
{
    private const string _verifications = "/api/v1/admin/verificaciones";

    private static Task<IdentityApiFactory> HostAsync() => IdentityApiFactory.CreateAsync(PanelReportKit.HostSettings);

    private static async Task<(ObjectId Id, byte[] NewHash)> SeedRecoveryAsync(IdentityApiFactory factory, ObjectId userId, bool recentActivity, DateTime createdAt, string state = "pendiente", string type = "tecnico")
    {
        var id = ObjectId.GenerateNewId();
        var hash = RandomNumberGenerator.GetBytes(32);
        await factory.Database.GetCollection<BsonDocument>("recuperaciones").InsertOneAsync(new BsonDocument
        {
            { "_id", id },
            { "usuarioId", userId },
            { "estado", state },
            { "tipo", type },
            { "actividadReciente", recentActivity },
            {
                "celularNuevoProtegido", new BsonDocument
                {
                    { "cifrado", new BsonBinaryData(RandomNumberGenerator.GetBytes(48)) },
                    { "cifradoVersion", 1 },
                    { "hash", new BsonBinaryData(hash) },
                    { "hashVersion", 1 },
                }
            },
            { "creadoEn", new BsonDateTime(createdAt) },
            { "actualizadoEn", new BsonDateTime(createdAt) },
        });
        return (id, hash);
    }

    private static async Task SeedSessionAsync(IdentityApiFactory factory, ObjectId userId, DateTime lastActivity)
    {
        await factory.Sessions.InsertOneAsync(new BsonDocument
        {
            { "_id", ObjectId.GenerateNewId() }, { "usuarioId", userId }, { "dispositivo", "Teléfono de prueba" }, { "revocada", false },
            { "huellaRenovacion", new BsonBinaryData(RandomNumberGenerator.GetBytes(32)) }, { "huellasUsadas", new BsonArray() },
            { "creadaEn", new BsonDateTime(lastActivity) }, { "ultimaActividad", new BsonDateTime(lastActivity) }, { "venceEn", new BsonDateTime(DateTime.UtcNow.AddDays(30)) },
        });
    }

    private static async Task<HttpResponseMessage> RejectAsync(HttpClient client, string? sub, ObjectId recovery)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/api/v1/me/recuperaciones/{recovery}/rechazo", UriKind.Relative));
        if (sub is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GatewayTestSupport.IssueToken(sub: sub, key: Convert.FromBase64String(IdentityApiFactory.SigningKeyBase64)));
        }

        return await client.SendAsync(request);
    }

    private static Task<BsonDocument> RecoveryAsync(IdentityApiFactory factory, ObjectId id) =>
        factory.Database.GetCollection<BsonDocument>("recuperaciones").Find(new BsonDocument("_id", id)).SingleAsync();

    private static async Task<byte[]> PhoneOfAsync(IdentityApiFactory factory, ObjectId user) =>
        (await factory.Users.Find(new BsonDocument("_id", user)).SingleAsync())["celularHash"].AsBsonBinaryData.Bytes;

    [Fact]
    public async Task Aprobado_Con_Actividad_Reciente_Antes_De_24_Horas_Queda_En_Espera_Y_El_Numero_No_Cambia_Hasta_Cumplirse_CA_039_E04()
    {
        using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var reviewer = await SeedPanelAccountAsync(factory.Services, ["verificador"]);
        var (user, _) = await SeedAccountAsync(factory.Users, true);
        await SeedSessionAsync(factory, user, DateTime.UtcNow.AddHours(-1));
        var before = await PhoneOfAsync(factory, user);
        var recovery = await SeedRecoveryAsync(factory, user, recentActivity: true, DateTime.UtcNow.AddHours(-2));

        using var response = await SendAsync(client, HttpMethod.Post, $"{_verifications}/{recovery.Id}/decision", Token(reviewer), new { decision = "aprobada" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = await RecoveryAsync(factory, recovery.Id);
        stored["estado"].AsString.Should().Be("aprobada_en_espera");
        stored["ejecutarEn"].ToUniversalTime().Should().BeCloseTo(stored["creadoEn"].ToUniversalTime().AddHours(24), TimeSpan.FromSeconds(2));
        (await PhoneOfAsync(factory, user)).Should().Equal(before, "el número no cambia hasta cumplir las 24 horas");
        (await factory.Sessions.CountDocumentsAsync(new BsonDocument { { "usuarioId", user }, { "revocada", true } })).Should().Be(0);
        var task = await factory.Database.GetCollection<BsonDocument>("tareas_programadas").Find(new BsonDocument { { "tipo", "EjecutarRecuperacion" }, { "claveNegocio", recovery.Id.ToString() } }).SingleAsync();
        task["programadaPara"].ToUniversalTime().Should().BeCloseTo(stored["ejecutarEn"].ToUniversalTime(), TimeSpan.FromSeconds(2));

        var execution = factory.Services.GetRequiredService<IRecoveryExecution>();
        (await execution.ExecuteWaitingAsync(recovery.Id, CancellationToken.None)).Should().BeFalse("el plazo todavía no se cumple");
        await factory.Database.GetCollection<BsonDocument>("recuperaciones").UpdateOneAsync(new BsonDocument("_id", recovery.Id), new BsonDocument("$set", new BsonDocument("ejecutarEn", new BsonDateTime(DateTime.UtcNow.AddMinutes(-1)))));
        (await execution.ExecuteWaitingAsync(recovery.Id, CancellationToken.None)).Should().BeTrue();
        (await PhoneOfAsync(factory, user)).Should().Equal(recovery.NewHash);
        (await RecoveryAsync(factory, recovery.Id))["estado"].AsString.Should().Be("aprobada");
        (await factory.Sessions.CountDocumentsAsync(new BsonDocument { { "usuarioId", user }, { "revocada", true } })).Should().Be(1, "al ejecutarse se cierran las sesiones");
        (await execution.ExecuteWaitingAsync(recovery.Id, CancellationToken.None)).Should().BeFalse("ya se ejecutó: la tarea es idempotente");
    }

    [Fact]
    public async Task Sin_Actividad_Reciente_La_Aprobacion_Surte_Efecto_De_Inmediato_CA_039_E04b()
    {
        using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var reviewer = await SeedPanelAccountAsync(factory.Services, ["verificador"]);
        var (user, _) = await SeedAccountAsync(factory.Users, true);
        await SeedSessionAsync(factory, user, DateTime.UtcNow.AddDays(-8));
        var recovery = await SeedRecoveryAsync(factory, user, recentActivity: false, DateTime.UtcNow.AddHours(-2));

        using var response = await SendAsync(client, HttpMethod.Post, $"{_verifications}/{recovery.Id}/decision", Token(reviewer), new { decision = "aprobada" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await RecoveryAsync(factory, recovery.Id))["estado"].AsString.Should().Be("aprobada");
        (await PhoneOfAsync(factory, user)).Should().Equal(recovery.NewHash);
    }

    [Theory]
    [InlineData("pendiente")]
    [InlineData("aprobada_en_espera")]
    public async Task El_Titular_Rechaza_El_Caso_Y_Queda_Invalidado_Sin_Que_El_Panel_Ni_La_Tarea_Lo_Ejecuten_CA_039_E04a(string state)
    {
        using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var reviewer = await SeedPanelAccountAsync(factory.Services, ["verificador"]);
        var (user, sub) = await SeedAccountAsync(factory.Users, true);
        var before = await PhoneOfAsync(factory, user);
        var recovery = await SeedRecoveryAsync(factory, user, recentActivity: true, DateTime.UtcNow.AddHours(-30), state);
        if (state == "aprobada_en_espera")
        {
            await factory.Database.GetCollection<BsonDocument>("recuperaciones").UpdateOneAsync(new BsonDocument("_id", recovery.Id), new BsonDocument("$set", new BsonDocument("ejecutarEn", new BsonDateTime(DateTime.UtcNow.AddMinutes(-1)))));
        }

        using var rejected = await RejectAsync(client, sub, recovery.Id);
        using var approve = await SendAsync(client, HttpMethod.Post, $"{_verifications}/{recovery.Id}/decision", Token(reviewer), new { decision = "aprobada" });
        var executed = await factory.Services.GetRequiredService<IRecoveryExecution>().ExecuteWaitingAsync(recovery.Id, CancellationToken.None);

        rejected.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await RecoveryAsync(factory, recovery.Id))["estado"].AsString.Should().Be("rechazado_por_titular");
        approve.StatusCode.Should().Be(HttpStatusCode.Conflict, "el panel ya no puede aprobarlo");
        executed.Should().BeFalse("la tarea no cambia el número al cumplirse el plazo");
        (await PhoneOfAsync(factory, user)).Should().Equal(before);
        var audit = await factory.Database.GetCollection<BsonDocument>("panel_auditoria").Find(new BsonDocument("evento", "recuperacion_rechazada_por_titular")).SingleAsync();
        audit["sub"].AsString.Should().Be(sub);
        audit["recursoId"].AsString.Should().Be(recovery.Id.ToString());
        audit.Names.Should().Contain("correlationId");
    }

    [Fact]
    public async Task Un_Tercero_Sin_Sesion_De_Esa_Cuenta_Recibe_401_O_404_Y_Un_Caso_Ya_Ejecutado_O_Vencido_409_CA_039_E05()
    {
        using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var (owner, ownerSub) = await SeedAccountAsync(factory.Users, true);
        var (_, strangerSub) = await SeedAccountAsync(factory.Users, false, "Demo Tercero");
        var pending = await SeedRecoveryAsync(factory, owner, recentActivity: false, DateTime.UtcNow.AddHours(-2));
        var executed = await SeedRecoveryAsync(factory, owner, recentActivity: false, DateTime.UtcNow.AddHours(-3), "aprobada");
        var expired = await SeedRecoveryAsync(factory, owner, recentActivity: false, DateTime.UtcNow.AddDays(-9), "vencida");

        using var anonymous = await RejectAsync(client, null, pending.Id);
        using var stranger = await RejectAsync(client, strangerSub, pending.Id);
        using var unknown = await RejectAsync(client, ownerSub, ObjectId.GenerateNewId());
        using var done = await RejectAsync(client, ownerSub, executed.Id);
        using var late = await RejectAsync(client, ownerSub, expired.Id);

        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        stranger.StatusCode.Should().Be(HttpStatusCode.NotFound, "no revela el caso");
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SafetyHost.ReadAsync(stranger)).GetProperty("code").GetString().Should().Be((await SafetyHost.ReadAsync(unknown)).GetProperty("code").GetString());
        done.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await SafetyHost.ReadAsync(done)).GetProperty("code").GetString().Should().Be("recovery_not_pending");
        late.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await RecoveryAsync(factory, pending.Id))["estado"].AsString.Should().Be("pendiente", "el tercero no cambió nada");
    }

    [Fact]
    public async Task El_Panel_Ve_Actividad_Reciente_Y_La_Verificacion_De_La_Persona_Tecnica_Sin_Fotos_CA_039_E01_CA_039_E03()
    {
        using var factory = await HostAsync();
        using var client = factory.CreateClient();
        var reviewer = await SeedPanelAccountAsync(factory.Services, ["verificador"]);
        var (user, sub) = await SeedAccountAsync(factory.Users, true);
        var verifiedAt = DateTime.UtcNow.AddDays(-20);
        await factory.Database.GetCollection<BsonDocument>("verificaciones").InsertOneAsync(new BsonDocument
        {
            { "_id", ObjectId.GenerateNewId() }, { "usuarioId", sub }, { "nivel", "basica" }, { "estado", "verificada" }, { "enviadoEn", new BsonDateTime(verifiedAt.AddHours(-1)) }, { "decididoEn", new BsonDateTime(verifiedAt) },
            { "fotos", new BsonArray() },
        });
        var recent = await SeedRecoveryAsync(factory, user, recentActivity: true, DateTime.UtcNow.AddHours(-1));
        var (clientUser, _) = await SeedAccountAsync(factory.Users, false, "Demo Cliente");
        var quiet = await SeedRecoveryAsync(factory, clientUser, recentActivity: false, DateTime.UtcNow.AddHours(-1), type: "cliente");

        using var recentResponse = await SendAsync(client, HttpMethod.Get, $"{_verifications}/{recent.Id}", Token(reviewer));
        using var quietResponse = await SendAsync(client, HttpMethod.Get, $"{_verifications}/{quiet.Id}", Token(reviewer));

        recentResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var recentJson = await JsonAsync(recentResponse);
        recentJson.GetProperty("tipo").GetString().Should().Be("recuperacion");
        recentJson.GetProperty("actividadReciente").GetBoolean().Should().BeTrue();
        recentJson.GetProperty("fotos").GetArrayLength().Should().Be(0, "ninguna foto ni biometría");
        var verification = recentJson.GetProperty("verificacion");
        verification.GetProperty("estado").GetString().Should().Be("verificada");
        verification.GetProperty("verificadaEn").GetDateTime().Should().BeCloseTo(verifiedAt, TimeSpan.FromSeconds(2));
        var raw = await recentResponse.Content.ReadAsStringAsync();
        raw.Should().NotContain("celular").And.NotContain("selfie").And.NotContain(sub);
        var quietJson = await JsonAsync(quietResponse);
        quietJson.GetProperty("actividadReciente").GetBoolean().Should().BeFalse();
        quietJson.TryGetProperty("verificacion", out _).Should().BeFalse("una cuenta de cliente no lleva verificación");
    }
}
