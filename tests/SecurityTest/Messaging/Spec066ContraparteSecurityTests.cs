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

public sealed class Spec066ContraparteSecurityTests
{
    private const string _issuer = "knock-identity";
    private const string _permission = "conversacion_contraparte";

    [Fact]
    public async Task Counterpart_RequiresTheIdentityServiceAndItsExplicitPermission_CA_066_06()
    {
        var id = ObjectId.GenerateNewId();
        var person = Guid.NewGuid().ToString("D");
        var fixture = await DocumentDbFixture.SharedAsync();
        var identityKey = RandomNumberGenerator.GetBytes(32);
        var marketKey = RandomNumberGenerator.GetBytes(32);
        await using var host = await Spec037InternoAvisosSeguridadTests.CreateHostAsync(fixture.ConnectionString, "s066_auth_" + id, marketKey, identityKey: identityKey);
        using var client = host.CreateClient();

        using var anonymous = await ReadAsync(client, id, null);
        using var user = await ReadAsync(client, id, TokenForge.Valid(person));
        using var market = await ReadAsync(client, id, Spec037InternoAvisosSeguridadTests.Mint("knock-market", marketKey, _permission, usuarioId: person));
        using var wrongPermission = await ReadAsync(client, id, Spec037InternoAvisosSeguridadTests.Mint(_issuer, identityKey, "exportacion", usuarioId: person));
        using var noPersonClaim = await ReadAsync(client, id, Spec037InternoAvisosSeguridadTests.Mint(_issuer, identityKey, _permission));

        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        user.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        market.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        wrongPermission.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        noPersonClaim.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Counterpart_ReturnsOnlyTheOtherParticipantAndTheirChatLabel_CA_066_07()
    {
        var fixture = await DocumentDbFixture.SharedAsync();
        var identityKey = RandomNumberGenerator.GetBytes(32);
        var id = ObjectId.GenerateNewId();
        var database = "s066_part_" + id;
        var customer = Guid.NewGuid().ToString("D");
        var technician = Guid.NewGuid().ToString("D");
        using var mongo = new MongoClient(fixture.ConnectionString);
        try
        {
            await mongo.GetDatabase(database).GetCollection<BsonDocument>("conversaciones").InsertOneAsync(new BsonDocument
            {
                ["_id"] = id,
                ["solicitudId"] = Guid.NewGuid().ToString("D"),
                ["tecnicoId"] = Guid.NewGuid().ToString("D"),
                ["clienteId"] = customer,
                ["tecnicoUsuarioId"] = technician,
                ["servicio"] = "Plomería",
                ["coloniaNombre"] = "Centro",
                ["tecnicoPublico"] = new BsonDocument { ["nombre"] = "Marcos\n R.", ["fotoUrl"] = "https://example.test/photo" },
                ["estado"] = "cerrada",
                ["elegido"] = false,
                ["ultimoMensajeEn"] = DateTime.UtcNow,
                ["noLeidosCliente"] = 0,
                ["noLeidosTecnico"] = 0,
                ["creadoEn"] = DateTime.UtcNow,
            });

            await using var host = await Spec037InternoAvisosSeguridadTests.CreateHostAsync(fixture.ConnectionString, database, RandomNumberGenerator.GetBytes(32), identityKey: identityKey);
            using var client = host.CreateClient();

            using var asCustomer = await ReadAsync(client, id, Token(identityKey, customer));
            using var asTechnician = await ReadAsync(client, id, Token(identityKey, technician));
            using var stranger = await ReadAsync(client, id, Token(identityKey, Guid.NewGuid().ToString("D")));
            using var missing = await ReadAsync(client, ObjectId.GenerateNewId(), Token(identityKey, customer));

            await AssertCounterpartAsync(asCustomer, technician, "Marcos R. · Plomería");
            await AssertCounterpartAsync(asTechnician, customer, "Cliente de Centro · Plomería");
            stranger.StatusCode.Should().Be(HttpStatusCode.NotFound);
            missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
            foreach (var error in new[] { stranger, missing })
            {
                var body = JsonElement.Parse(await error.Content.ReadAsStringAsync());
                body.GetProperty("code").GetString().Should().Be("conversation_not_found");
            }
        }
        finally
        {
            await mongo.DropDatabaseAsync(database);
        }
    }

    private static Task<HttpResponseMessage> ReadAsync(HttpClient client, ObjectId id, string? token) =>
        SecureHttp.SendAsync(client, HttpMethod.Get, $"/api/v1/interno/conversaciones/{id}/contraparte", bearer: token);

    private static string Token(byte[] key, string subject) =>
        Spec037InternoAvisosSeguridadTests.Mint(_issuer, key, _permission, usuarioId: subject);

    private static async Task AssertCounterpartAsync(HttpResponseMessage response, string subject, string label)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl?.NoStore.Should().BeTrue();
        var body = JsonElement.Parse(await response.Content.ReadAsStringAsync());
        body.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("contraparteUsuarioId", "etiqueta");
        body.GetProperty("contraparteUsuarioId").GetString().Should().Be(subject);
        body.GetProperty("etiqueta").GetString().Should().Be(label);
    }
}
