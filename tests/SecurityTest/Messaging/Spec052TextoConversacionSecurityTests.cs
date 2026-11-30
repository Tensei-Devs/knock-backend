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

/// <summary>Spec 052, enmienda 2026-11-30: la ruta interna del texto con Mensajería y MongoDB reales.</summary>
public sealed class Spec052TextoConversacionSecurityTests
{
    private const string _issuer = "knock-market";
    private const string _permission = "conversacion_texto";

    [Fact]
    public async Task Text_IsOnlyForTheTechnicianOfAnOpenConversation_AndIsClean_CA_052_E01_CA_052_E02_CA_052_E03()
    {
        var fixture = await DocumentDbFixture.SharedAsync();
        var marketKey = RandomNumberGenerator.GetBytes(32);
        var identityKey = RandomNumberGenerator.GetBytes(32);
        var open = ObjectId.GenerateNewId();
        var closed = ObjectId.GenerateNewId();
        var database = "s052_texto_" + open;
        var customer = Guid.NewGuid().ToString("D");
        var technician = Guid.NewGuid().ToString("D");
        using var mongo = new MongoClient(fixture.ConnectionString);
        try
        {
            var db = mongo.GetDatabase(database);
            await db.GetCollection<BsonDocument>("conversaciones").InsertManyAsync(
            [
                Conversation(open, "abierta", customer, technician),
                Conversation(closed, "cerrada", customer, technician),
            ]);
            var now = DateTime.UtcNow;
            await db.GetCollection<BsonDocument>("mensajes").InsertManyAsync(
            [
                Message(open, "cliente", customer, "Gotea. Mi número es 771 123 4567 y vivo en Calle Hidalgo 123", now.AddMinutes(-2)),
                Message(open, "tecnico", technician, "Escríbeme a juan@example.com", now.AddMinutes(-1)),
                Message(closed, "cliente", customer, "Hola", now),
            ]);
            await using var host = await Spec037InternoAvisosSeguridadTests.CreateHostAsync(fixture.ConnectionString, database, marketKey, identityKey: identityKey);
            using var client = host.CreateClient();

            using var ok = await ReadAsync(client, open, Token(marketKey, technician));
            ok.StatusCode.Should().Be(HttpStatusCode.OK);
            ok.Headers.CacheControl?.NoStore.Should().BeTrue();
            var raw = await ok.Content.ReadAsStringAsync();
            raw.Should().NotContain("771 123 4567").And.NotContain("Hidalgo").And.NotContain("juan@example.com")
                .And.NotContain(customer).And.NotContain(technician);
            var messages = JsonElement.Parse(raw).GetProperty("mensajes").EnumerateArray().ToList();
            messages.Select(m => m.GetProperty("autor").GetString()).Should().Equal("cliente", "tecnico");
            messages[0].EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("autor", "texto");

            foreach (var (conversation, person) in new[] { (open, customer), (open, Guid.NewGuid().ToString("D")), (closed, technician), (ObjectId.GenerateNewId(), technician) })
            {
                using var response = await ReadAsync(client, conversation, Token(marketKey, person));
                response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            }

            using var anonymous = await ReadAsync(client, open, null);
            using var user = await ReadAsync(client, open, TokenForge.Valid(technician));
            using var identity = await ReadAsync(client, open, Spec037InternoAvisosSeguridadTests.Mint("knock-identity", identityKey, _permission, usuarioId: technician));
            using var wrongPermission = await ReadAsync(client, open, Spec037InternoAvisosSeguridadTests.Mint(_issuer, marketKey, "solicitud_nueva", usuarioId: technician));
            using var noPerson = await ReadAsync(client, open, Spec037InternoAvisosSeguridadTests.Mint(_issuer, marketKey, _permission));

            anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            user.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            foreach (var forbidden in new[] { identity, wrongPermission, noPerson })
            {
                forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
                (await forbidden.Content.ReadAsStringAsync()).Should().Contain("service_not_allowed");
            }
        }
        finally
        {
            await mongo.DropDatabaseAsync(database);
        }
    }

    private static string Token(byte[] key, string person) => Spec037InternoAvisosSeguridadTests.Mint(_issuer, key, _permission, usuarioId: person);

    private static BsonDocument Conversation(ObjectId id, string state, string customer, string technician) => new()
    {
        ["_id"] = id,
        ["solicitudId"] = Guid.NewGuid().ToString("D"),
        ["tecnicoId"] = Guid.NewGuid().ToString("D"),
        ["clienteId"] = customer,
        ["tecnicoUsuarioId"] = technician,
        ["servicio"] = "Plomería",
        ["coloniaNombre"] = "Centro",
        ["tecnicoPublico"] = new BsonDocument { ["nombre"] = "Marcos R.", ["fotoUrl"] = "https://example.test/photo" },
        ["estado"] = state,
        ["elegido"] = false,
        ["ultimoMensajeEn"] = DateTime.UtcNow,
        ["noLeidosCliente"] = 0,
        ["noLeidosTecnico"] = 0,
        ["creadoEn"] = DateTime.UtcNow,
    };

    private static BsonDocument Message(ObjectId conversation, string role, string author, string text, DateTime createdAt) => new()
    {
        ["conversacionId"] = conversation,
        ["mensajeId"] = Guid.NewGuid().ToString("D"),
        ["autorRol"] = role,
        ["autorId"] = author,
        ["texto"] = text,
        ["contactoOculto"] = false,
        ["creadoEn"] = createdAt,
    };

    private static Task<HttpResponseMessage> ReadAsync(HttpClient client, ObjectId id, string? token) =>
        SecureHttp.SendAsync(client, HttpMethod.Get, $"/api/v1/interno/conversaciones/{id}/texto", bearer: token);
}
