using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using Knock.SecurityTest.Support;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.SecurityTest.Messaging;

/// <summary>
/// Spec 039 (ELI-02, CA-E03) y spec 037 (PRE-03, CA-E03), con MongoDB real y solo datos ficticios: <c>POST /api/v1/interno/cuentas/{usuarioId}/eliminada</c> y <c>GET .../eliminacion/verificacion</c> de Mensajería.
/// Solo responden a Identidad con el permiso <c>cuenta-eliminada</c> y un token de esa misma persona, y solo borran lo de esa persona.
/// </summary>
public sealed class Spec039CuentaEliminadaMensajeriaTests
{
    private const string _identity = "knock-identity";
    private const string _permission = "cuenta-eliminada";

    private static string Erase(string person) => $"/api/v1/interno/cuentas/{person}/eliminada";

    private static string Verify(string person) => $"/api/v1/interno/cuentas/{person}/eliminacion/verificacion";

    private static string Credential(byte[] key, string person) => Spec037InternoAvisosSeguridadTests.Mint(_identity, key, _permission, usuarioId: person);

    [Fact]
    public async Task Erase_RefusesAnythingButIdentityWithThePermissionAndThePersonOfTheRoute_CA_039_E03()
    {
        var fixture = await DocumentDbFixture.SharedAsync();
        var identityKey = RandomNumberGenerator.GetBytes(32);
        var marketKey = RandomNumberGenerator.GetBytes(32);
        await using var host = await Spec037InternoAvisosSeguridadTests.CreateHostAsync(fixture.ConnectionString, "s039_cuenta_auth_" + ObjectId.GenerateNewId(), marketKey, identityKey: identityKey);
        using var client = host.CreateClient();
        var me = Guid.NewGuid().ToString("D");

        foreach (var (method, route) in new[] { (HttpMethod.Post, Erase(me)), (HttpMethod.Get, Verify(me)) })
        {
            using var anonymous = await SecureHttp.SendAsync(client, method, route);
            using var userToken = await SecureHttp.SendAsync(client, method, route, bearer: TokenForge.Valid(me));
            using var otherPerson = await SecureHttp.SendAsync(client, method, route, bearer: Credential(identityKey, Guid.NewGuid().ToString("D")));
            using var noPermission = await SecureHttp.SendAsync(client, method, route, bearer: Spec037InternoAvisosSeguridadTests.Mint(_identity, identityKey, "exportacion", usuarioId: me));
            using var fromMarket = await SecureHttp.SendAsync(client, method, route, bearer: Spec037InternoAvisosSeguridadTests.Mint("knock-market", marketKey, _permission, usuarioId: me));
            using var foreignKey = await SecureHttp.SendAsync(client, method, route, bearer: Credential(RandomNumberGenerator.GetBytes(32), me));

            anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            userToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "un token de persona no es un token de servicio");
            otherPerson.StatusCode.Should().Be(HttpStatusCode.Forbidden, "un token capturado no sirve para otra persona");
            noPermission.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            fromMarket.StatusCode.Should().Be(HttpStatusCode.Forbidden, "solo Identidad avisa de la eliminación");
            foreignKey.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task Erase_DeletesDevicesNoticesAndPreferencesOfThePersonOnly_AndVerificationTurnsFalse_CA_037_E03()
    {
        var fixture = await DocumentDbFixture.SharedAsync();
        var name = "s039_cuenta_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        var identityKey = RandomNumberGenerator.GetBytes(32);
        using var mongo = new MongoClient(fixture.ConnectionString);
        try
        {
            var me = Guid.NewGuid().ToString("D");
            var other = Guid.NewGuid().ToString("D");
            var database = mongo.GetDatabase(name);
            await database.GetCollection<BsonDocument>("notifications.dispositivos").InsertManyAsync([new BsonDocument { ["personaId"] = me }, new BsonDocument { ["personaId"] = other }]);
            await database.GetCollection<BsonDocument>("avisos").InsertManyAsync([new BsonDocument { ["usuarioId"] = me }, new BsonDocument { ["usuarioId"] = other }]);
            await database.GetCollection<BsonDocument>("preferencias_avisos").InsertManyAsync([new BsonDocument { ["usuarioId"] = me }, new BsonDocument { ["usuarioId"] = other }]);
            await using var host = await Spec037InternoAvisosSeguridadTests.CreateHostAsync(fixture.ConnectionString, name, RandomNumberGenerator.GetBytes(32), identityKey: identityKey);
            using var client = host.CreateClient();

            (await PendingAsync(client, identityKey, me)).Should().BeTrue();
            using var erased = await SecureHttp.SendAsync(client, HttpMethod.Post, Erase(me), bearer: Credential(identityKey, me));
            using var again = await SecureHttp.SendAsync(client, HttpMethod.Post, Erase(me), bearer: Credential(identityKey, me));

            erased.StatusCode.Should().Be(HttpStatusCode.Accepted);
            again.StatusCode.Should().Be(HttpStatusCode.Accepted, "repetirlo es idempotente");
            (await PendingAsync(client, identityKey, me)).Should().BeFalse();
            (await PendingAsync(client, identityKey, other)).Should().BeTrue("lo de otra persona sigue ahí");
            foreach (var (collection, field) in new[] { ("notifications.dispositivos", "personaId"), ("avisos", "usuarioId"), ("preferencias_avisos", "usuarioId") })
            {
                (await database.GetCollection<BsonDocument>(collection).CountDocumentsAsync(new BsonDocument(field, me))).Should().Be(0, collection);
                (await database.GetCollection<BsonDocument>(collection).CountDocumentsAsync(new BsonDocument(field, other))).Should().Be(1, collection);
            }
        }
        finally
        {
            await mongo.DropDatabaseAsync(name);
        }
    }

    private static async Task<bool> PendingAsync(HttpClient client, byte[] identityKey, string person)
    {
        using var response = await SecureHttp.SendAsync(client, HttpMethod.Get, Verify(person), bearer: Credential(identityKey, person));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonElement.Parse(await response.Content.ReadAsStringAsync()).GetProperty("pendiente").GetBoolean();
    }
}
