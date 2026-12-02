using System.Net;
using System.Security.Cryptography;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using Knock.SecurityTest.Support;
using MongoDB.Bson;

namespace Knock.SecurityTest.Messaging;

/// <summary>
/// Caso común de los avisos de texto fijo al técnico que Mercado entrega a <c>POST /api/v1/interno/avisos</c> (specs 051 y 064): un dato extra o el
/// rol cliente responden 422 sin repetir el texto, y el permiso de otro tipo responde 403. MongoDB real; solo datos ficticios.
/// </summary>
internal static class AvisoTecnicoRechazos
{
    private const string _path = "/api/v1/interno/avisos";

    public static async Task DatosExtraRolClienteOSinPermisoSeRechazanAsync(string type, string eventPrefix)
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
        var credential = Spec037InternoAvisosSeguridadTests.Mint("knock-market", marketKey, type);
        string Id() => eventPrefix + ":" + Guid.NewGuid().ToString("N");

        using var withText = await SecureHttp.PostJsonAsync(
            client, _path, new { eventoId = Id(), tipo = type, destinatarioId = Guid.NewGuid().ToString("D"), rol = "tecnico", recurso = visit, texto = extra }, credential);
        using var clientRole = await SecureHttp.PostJsonAsync(
            client, _path, new { eventoId = Id(), tipo = type, destinatarioId = Guid.NewGuid().ToString("D"), rol = "cliente", recurso = visit }, credential);
        using var otherPermission = await SecureHttp.PostJsonAsync(
            client, _path, new { eventoId = Id(), tipo = type, destinatarioId = Guid.NewGuid().ToString("D"), rol = "tecnico", recurso = visit }, Spec037InternoAvisosSeguridadTests.Mint("knock-market", marketKey, "opinion_oculta"));

        withText.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        clientRole.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        otherPermission.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await withText.Content.ReadAsStringAsync()).Should().NotContain(extra);
    }
}
