extern alias IdentityApi;

using System.Net;
using AwesomeAssertions;
using IdentityApi::Knock.Identity.Api.Modules.Moderation.Dtos;
using IdentityApi::Knock.Identity.Api.Modules.Moderation.Services;
using IdentityApi::Knock.Identity.Api.Modules.Panel.Data;
using IdentityApi::Knock.Identity.Api.Modules.Sesiones.Services;
using Knock.IntegrationTest.Support;
using Knock.SecurityTest.Support;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.SecurityTest.Identity;

/// <summary>
/// Specs 053 y 039: abrir y decidir una verificación sembrada exige la sesión del panel con el rol de verificación, y cada persona solo ve su propia exportación. Identidad real en Production con
/// MongoDB y Redis reales. Solo datos ficticios.
/// </summary>
public sealed class AccesoPanelYExportacionSecurityTests
{
    private const string _verifications = "/api/v1/admin/verificaciones/";
    private const string _exports = "/api/v1/me/exportaciones";

    private static readonly string[] _reviewEvents = ["verificacion_abierta", "verificacion_decidida"];

    [Fact]
    public async Task OnlyTheVerifier_OpensAndDecidesAnotherPersonsVerification_CA_053_03_CA_053_08()
    {
        await using var factory = await SecurityIdentityFactory.CreateAsync(PanelReportKit.HostSettings);
        await using var app = await PanelAppAsync(factory);
        using var client = app.CreateClient();
        var owner = TokenForge.Sub();
        var id = await SeedVerificationAsync(factory, owner);
        var verifications = factory.Database.GetCollection<BsonDocument>("verificaciones");
        var audit = factory.Database.GetCollection<BsonDocument>("panel_auditoria");
        var byResource = Builders<BsonDocument>.Filter.Eq("recursoId", id.ToString());
        var before = (await verifications.Find(Builders<BsonDocument>.Filter.Eq("_id", id)).SingleAsync()).ToJson();
        var moderator = await PanelReportKit.SeedPanelAccountAsync(app.Services, ["moderador"]);
        (string? Token, HttpStatusCode Status)[] intruders =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokenForge.Valid(owner), HttpStatusCode.Unauthorized),
            (TokenForge.Valid(), HttpStatusCode.Unauthorized),
            (PanelReportKit.Token(moderator), HttpStatusCode.Forbidden),
        ];

        foreach (var (token, status) in intruders)
        {
            using var open = await SecureHttp.SendAsync(client, HttpMethod.Get, _verifications + id, bearer: token);
            using var decide = await SecureHttp.PostJsonAsync(client, _verifications + id + "/decision", new { decision = "aprobada" }, token);

            await SecureHttp.AssertProblemAsync(open, status, owner, "/fotos/");
            await SecureHttp.AssertProblemAsync(decide, status, owner);
        }

        (await verifications.Find(Builders<BsonDocument>.Filter.Eq("_id", id)).SingleAsync()).ToJson().Should().Be(before, "una petición rechazada no cambia nada");
        var opened = byResource & Builders<BsonDocument>.Filter.In("evento", _reviewEvents);
        (await audit.CountDocumentsAsync(opened)).Should().Be(0, "nadie abrió ni decidió");

        var verifier = PanelReportKit.Token(await PanelReportKit.SeedPanelAccountAsync(app.Services, ["verificador"]));
        using var allowedOpen = await SecureHttp.SendAsync(client, HttpMethod.Get, _verifications + id, bearer: verifier);
        using var allowedDecision = await PanelReportKit.SendAsync(client, HttpMethod.Post, _verifications + id + "/decision", verifier, new { decision = "aprobada" });

        allowedOpen.StatusCode.Should().Be(HttpStatusCode.OK, "el verificador sí abre");
        (await allowedOpen.Content.ReadAsStringAsync()).Should().Contain($"{_verifications}{id}/fotos/ine_frente?vence=");
        allowedDecision.StatusCode.Should().Be(HttpStatusCode.OK, "el verificador sí decide");
        (await verifications.Find(Builders<BsonDocument>.Filter.Eq("_id", id)).SingleAsync())["estado"].AsString.Should().Be("verificada");
    }

    [Fact]
    public async Task OnlyTheVerifier_SeesAPhotoWithALiveSignedLink_AndItIsAudited_CA_053_F01_CA_053_F03_CA_053_F09()
    {
        await using var factory = await SecurityIdentityFactory.CreateAsync(PanelReportKit.HostSettings);
        await using var app = await PanelAppAsync(factory);
        using var client = app.CreateClient();
        var owner = TokenForge.Sub();
        var id = await SeedVerificationAsync(factory, owner);
        var audit = factory.Database.GetCollection<BsonDocument>("panel_auditoria");
        var viewed = Builders<BsonDocument>.Filter.Eq("evento", "verificacion_foto_vista") & Builders<BsonDocument>.Filter.Eq("recursoId", $"{id}:ine_frente");
        var verifier = PanelReportKit.Token(await PanelReportKit.SeedPanelAccountAsync(app.Services, ["verificador"]));
        var moderator = PanelReportKit.Token(await PanelReportKit.SeedPanelAccountAsync(app.Services, ["moderador"]));
        using var open = await SecureHttp.SendAsync(client, HttpMethod.Get, _verifications + id, bearer: verifier);
        var link = System.Text.Json.JsonElement.Parse(await open.Content.ReadAsStringAsync()).GetProperty("fotos")[0].GetProperty("url").GetString()!;
        var tampered = link[..^1] + (link[^1] == '0' ? '1' : '0');
        (string? Token, string Url, HttpStatusCode Status)[] refused =
        [
            (null, link, HttpStatusCode.Unauthorized),
            (TokenForge.Valid(owner), link, HttpStatusCode.Unauthorized),
            (moderator, link, HttpStatusCode.Forbidden),
            (verifier, tampered, HttpStatusCode.Forbidden),
        ];

        foreach (var (token, url, status) in refused)
        {
            using var denied = await SecureHttp.SendAsync(client, HttpMethod.Get, url, bearer: token);

            await SecureHttp.AssertProblemAsync(denied, status, owner);
        }

        (await audit.CountDocumentsAsync(viewed)).Should().Be(0, "nadie vio la foto");
        using var seen = await SecureHttp.SendAsync(client, HttpMethod.Get, link, bearer: verifier);

        seen.StatusCode.Should().Be(HttpStatusCode.OK);
        seen.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        seen.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await seen.Content.ReadAsByteArrayAsync()).Should().Equal(FakePhotoReader.Photo);
        (await audit.CountDocumentsAsync(viewed)).Should().Be(1, "queda registrado quién la vio");
    }

    [Fact]
    public async Task AnotherPerson_NeitherSeesNorChangesMyExport_CA_039_35()
    {
        var hosts = await SecurityHosts.SharedAsync();
        var owner = await hosts.Identity.SignInAsync(hosts.IdentityClient);
        var other = await hosts.Identity.SignInAsync(hosts.IdentityClient);
        using var requested = await SecureHttp.SendAsync(hosts.IdentityClient, HttpMethod.Post, _exports, bearer: owner.AccessToken);
        requested.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var byOwner = Builders<BsonDocument>.Filter.Eq("sub", owner.Sub);
        var before = (await hosts.Identity.Users.Find(byOwner).SingleAsync()).ToJson();

        using var foreignRead = await SecureHttp.SendAsync(hosts.IdentityClient, HttpMethod.Get, _exports + "/ultima", bearer: other.AccessToken);
        // El cuerpo con el identificador ajeno no cuenta: la exportación se pide para quien lleva el token.
        using var foreignRequest = await SecureHttp.PostJsonAsync(hosts.IdentityClient, _exports, new { sub = owner.Sub, usuarioId = owner.Sub }, other.AccessToken);

        var problem = await SecureHttp.AssertProblemAsync(foreignRead, HttpStatusCode.NotFound, owner.Sub);
        problem.Should().Contain("export_not_found");
        foreignRequest.StatusCode.Should().Be(HttpStatusCode.Accepted, "pide la suya: la de otra persona en curso no la bloquea");
        (await hosts.Identity.Users.Find(byOwner).SingleAsync()).ToJson().Should().Be(before, "la cuenta ajena no cambia");

        using var ownRead = await SecureHttp.SendAsync(hosts.IdentityClient, HttpMethod.Get, _exports + "/ultima", bearer: owner.AccessToken);

        ownRead.StatusCode.Should().Be(HttpStatusCode.OK, "su dueño sí la ve");
        (await ownRead.Content.ReadAsStringAsync()).Should().Contain("en_preparacion");
    }

    private static async Task<WebApplicationFactory<LoginService>> PanelAppAsync(SecurityIdentityFactory factory)
    {
        var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<IVerificationPhotoReader>(new FakePhotoReader())));
        await app.Services.GetRequiredService<PanelAuditoriaStore>().EnsureIndexesAsync(CancellationToken.None);
        return app;
    }

    private static async Task<ObjectId> SeedVerificationAsync(SecurityIdentityFactory factory, string owner)
    {
        var id = ObjectId.GenerateNewId();
        var photos = new BsonArray
        {
            new BsonDocument { ["tipo"] = "ine_frente", ["estado"] = "cifrada", ["blob"] = $"f/{id}/ine_frente" },
        };
        await factory.Database.GetCollection<BsonDocument>("verificaciones").InsertOneAsync(new BsonDocument
        {
            ["_id"] = id,
            ["usuarioId"] = owner,
            ["nivel"] = "basica",
            ["estado"] = "en_revision",
            ["curpHmac"] = id.ToString(),
            ["curpVigente"] = true,
            ["llaveEnvuelta"] = "llave-ficticia",
            ["llaveKekVersion"] = "test-kek",
            ["fotos"] = photos,
            ["enviadoEn"] = DateTime.UtcNow.AddHours(-1),
            ["creadoEn"] = DateTime.UtcNow.AddDays(-1),
        });
        return id;
    }

    private sealed class FakePhotoReader : IVerificationPhotoReader
    {
        public static readonly byte[] Photo = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

        public Task<VerificationPhotoContent?> ReadAsync(string verificationId, string photoType, CancellationToken cancellationToken) =>
            Task.FromResult<VerificationPhotoContent?>(new VerificationPhotoContent(Photo, "image/jpeg"));
    }
}
