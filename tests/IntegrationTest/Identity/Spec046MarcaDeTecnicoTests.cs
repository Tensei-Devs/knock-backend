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
/// Spec 046 (R-60, CA-79): <c>POST /api/v1/interno/tecnicos-registrados</c> en Identidad pone <c>usuarios.esTecnico = true</c>, sube <c>version</c> una sola vez aunque el aviso se repita y se rechaza sin token de Mercado,
/// sin el permiso o con campos de más. MongoDB real; solo datos ficticios.
/// </summary>
public sealed class Spec046MarcaDeTecnicoTests
{
    private const string _path = "/api/v1/interno/tecnicos-registrados";
    private const string _grant = "tecnico-registrado";

    private static string ServiceToken(string permission = _grant) =>
        InternalServiceTokens.Issue("n/a", "n/a", [permission], "knock-market", "knock-identity");

    private static object EventBody(string sub) => new { eventoId = $"TecnicoRegistrado:{sub}", tipo = "TecnicoRegistrado", usuarioId = sub };

    private static async Task<HttpResponseMessage> Deliver(HttpClient client, object body, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_path, UriKind.Relative)) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Aviso_Marca_La_Cuenta_Una_Sola_Vez_Aunque_Se_Repita_CA_046_79()
    {
        await using var factory = await IdentityApiFactory.CreateAsync(new Dictionary<string, string?> { ["Security:InternalTokens:MarketKey"] = InternalServiceTokens.KeyBase64 });
        using var client = factory.CreateClient();
        var sub = Guid.NewGuid().ToString("D");
        var users = factory.Database.GetCollection<BsonDocument>("usuarios");
        await users.InsertOneAsync(new BsonDocument { ["sub"] = sub, ["esTecnico"] = false, ["estado"] = "activa", ["version"] = 1 });

        using var first = await Deliver(client, EventBody(sub), ServiceToken());
        using var second = await Deliver(client, EventBody(sub), ServiceToken());
        using var unknown = await Deliver(client, EventBody(Guid.NewGuid().ToString("D")), ServiceToken());

        new[] { first, second, unknown }.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Accepted);
        var stored = await users.Find(Builders<BsonDocument>.Filter.Eq("sub", sub)).SingleAsync();
        stored["esTecnico"].AsBoolean.Should().BeTrue();
        stored["version"].AsInt32.Should().Be(2);
    }

    [Fact]
    public async Task Sin_Token_Sin_Permiso_O_Con_Campos_De_Mas_Se_Rechaza_Y_No_Marca_CA_046_79()
    {
        await using var factory = await IdentityApiFactory.CreateAsync(new Dictionary<string, string?> { ["Security:InternalTokens:MarketKey"] = InternalServiceTokens.KeyBase64 });
        using var client = factory.CreateClient();
        var sub = Guid.NewGuid().ToString("D");
        var users = factory.Database.GetCollection<BsonDocument>("usuarios");
        await users.InsertOneAsync(new BsonDocument { ["sub"] = sub, ["esTecnico"] = false, ["estado"] = "activa", ["version"] = 1 });

        using var anonymous = await Deliver(client, EventBody(sub), null);
        using var otherPermission = await Deliver(client, EventBody(sub), ServiceToken("cambio-de-oficio"));
        using var extra = await Deliver(client, new { eventoId = "TecnicoRegistrado:x", tipo = "TecnicoRegistrado", usuarioId = sub, telefono = "5500001234" }, ServiceToken());
        using var badSub = await Deliver(client, EventBody("no-es-un-sub"), ServiceToken());

        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        otherPermission.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        extra.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        badSub.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await extra.Content.ReadAsStringAsync()).Should().NotContain("5500001234");
        (await users.Find(Builders<BsonDocument>.Filter.Eq("sub", sub)).SingleAsync())["esTecnico"].AsBoolean.Should().BeFalse();
    }
}
