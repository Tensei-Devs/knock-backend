using System.Net;
using System.Security.Cryptography;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using Knock.SecurityTest.Support;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.SecurityTest.Messaging;

/// <summary>
/// Spec 051, enmienda del 2026-12-01 (AVI-01 a AVI-03, CA-E01 a CA-E03): el aviso <c>opinion_nueva</c> que Mercado entrega a <c>POST /api/v1/interno/avisos</c> es de texto fijo, solo para el técnico,
/// una sola vez por <c>eventoId</c> y solo con el permiso del tipo. MongoDB real; solo datos ficticios.
/// </summary>
public sealed class Spec051AvisoOpinionNuevaTests
{
    private const string _path = "/api/v1/interno/avisos";
    private const string _type = "opinion_nueva";

    [Fact]
    public async Task Aviso_Se_Entrega_Una_Sola_Vez_Con_Texto_Fijo_Y_Solo_El_Tecnico_Lo_Ve_CA_051_E01_CA_051_E02_CA_051_E03()
    {
        var fixture = await DocumentDbFixture.SharedAsync();
        var name = "s051_aviso_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        var marketKey = RandomNumberGenerator.GetBytes(32);
        using var mongo = new MongoClient(fixture.ConnectionString);
        try
        {
            await using var host = await Spec037InternoAvisosSeguridadTests.CreateHostAsync(fixture.ConnectionString, name, marketKey);
            using var client = host.CreateClient();
            var technician = Guid.NewGuid().ToString("D");
            var author = Guid.NewGuid().ToString("D");
            var visit = ObjectId.GenerateNewId().ToString();
            var body = new { eventoId = "OpinionCreada:" + Guid.NewGuid().ToString("N"), tipo = _type, destinatarioId = technician, rol = "tecnico", recurso = visit };
            var credential = Spec037InternoAvisosSeguridadTests.Mint("knock-market", marketKey, _type);

            using var first = await SecureHttp.PostJsonAsync(client, _path, body, credential);
            using var again = await SecureHttp.PostJsonAsync(client, _path, body, credential);
            using var list = await SecureHttp.SendAsync(client, HttpMethod.Get, "/api/v1/avisos", bearer: TokenForge.Valid(technician));
            using var authorList = await SecureHttp.SendAsync(client, HttpMethod.Get, "/api/v1/avisos", bearer: TokenForge.Valid(author));

            first.StatusCode.Should().Be(HttpStatusCode.Accepted);
            again.StatusCode.Should().Be(HttpStatusCode.Accepted);
            var items = (await SecureHttp.ReadJsonAsync(list)).GetProperty("items");
            items.GetArrayLength().Should().Be(1, "el mismo evento entregado dos veces produce un solo aviso");
            items[0].GetProperty("titulo").GetString().Should().Be("Opinión nueva");
            items[0].GetProperty("tipo").GetString().Should().Be("visitas");
            items[0].GetProperty("comoRol").GetString().Should().Be("tecnico");
            items[0].GetProperty("destino").GetProperty("id").GetString().Should().Be(visit);
            (await SecureHttp.ReadJsonAsync(list)).ToString().Should().NotContain("estrella").And.NotContain("calificacion");
            (await SecureHttp.ReadJsonAsync(authorList)).GetProperty("items").GetArrayLength().Should().Be(0, "quien escribió la opinión no recibe aviso");
        }
        finally
        {
            await mongo.DropDatabaseAsync(name);
        }
    }

    [Fact]
    public async Task Aviso_Con_Datos_Extra_Rol_Cliente_O_Sin_Permiso_Se_Rechaza_Sin_Repetir_El_Texto_CA_051_E03()
    {
        var marketKey = RandomNumberGenerator.GetBytes(32);
        await using var host = await SecurityMessagingFactory.CreateAsync(new Dictionary<string, string?>
        {
            ["Security:InternalTokens:MarketKey"] = Convert.ToBase64String(marketKey),
            ["Security:InternalTokens:IdentityKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        });
        using var client = host.CreateClient();
        var visit = ObjectId.GenerateNewId().ToString();
        var extra = "extra-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        var credential = Spec037InternoAvisosSeguridadTests.Mint("knock-market", marketKey, _type);
        static string Id() => "OpinionCreada:" + Guid.NewGuid().ToString("N");

        using var withText = await SecureHttp.PostJsonAsync(
            client, _path, new { eventoId = Id(), tipo = _type, destinatarioId = Guid.NewGuid().ToString("D"), rol = "tecnico", recurso = visit, texto = extra }, credential);
        using var clientRole = await SecureHttp.PostJsonAsync(
            client, _path, new { eventoId = Id(), tipo = _type, destinatarioId = Guid.NewGuid().ToString("D"), rol = "cliente", recurso = visit }, credential);
        using var otherPermission = await SecureHttp.PostJsonAsync(
            client, _path, new { eventoId = Id(), tipo = _type, destinatarioId = Guid.NewGuid().ToString("D"), rol = "tecnico", recurso = visit }, Spec037InternoAvisosSeguridadTests.Mint("knock-market", marketKey, "opinion_oculta"));

        withText.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        clientRole.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        otherPermission.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await withText.Content.ReadAsStringAsync()).Should().NotContain(extra);
    }
}
