using System.Net;
using AwesomeAssertions;
using MongoDB.Bson;
using Xunit;

namespace Knock.IntegrationTest.Trust;

/// <summary>
/// Spec 053, VER-06 (CA-F01, CA-F03 y CA-F04): el panel ve la foto descifrada por su ruta real y el enlace firmado de VER-04. MongoDB real y Azurite real con el almacén de producción: la foto se cifra
/// de verdad al sembrar y se descifra de verdad al leer. Solo datos ficticios.
/// </summary>
public sealed class Spec053FotosDescifradasTests
{
    [Fact]
    public async Task OpeningThenReading_ReturnsTheDecryptedPhotoInMemory_AuditsWhoSawIt_AndGoneAfterTheDecision_CA_053_F01_CA_053_F04()
    {
        await using var mundo = await Spec057Mundo.StartAsync(conAzurite: true);
        var verificacion = await mundo.SeedUnderReviewAsync(DateTime.UtcNow.AddHours(-2));
        var (sub, token) = await mundo.VerifierAsync();
        using var abierta = await mundo.OpenAsync(token, verificacion.Id);
        var link = System.Text.Json.JsonElement.Parse(await abierta.Content.ReadAsStringAsync()).GetProperty("fotos").EnumerateArray()
            .Single(foto => foto.GetProperty("tipo").GetString() == "selfie").GetProperty("url").GetString()!;

        using var foto = await mundo.GetAsync(token, link);

        foto.StatusCode.Should().Be(HttpStatusCode.OK);
        foto.Content.Headers.ContentType!.MediaType.Should().Be("image/jpeg");
        foto.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await foto.Content.ReadAsByteArrayAsync()).Should().Equal(verificacion.Fotos["selfie"], "es la foto original, no el archivo cifrado");
        var vistas = (await mundo.AuditOfAsync(verificacion.Id)).Where(e => e["evento"] == "verificacion_foto_vista").ToList();
        vistas.Should().ContainSingle();
        vistas[0]["sub"].AsString.Should().Be(sub);
        vistas[0].ToJson().Should().NotContain(link, "el enlace no se registra");

        using var decidida = await mundo.DecideAsync(token, verificacion.Id, "aprobada");
        decidida.StatusCode.Should().Be(HttpStatusCode.OK);
        using var despues = await mundo.GetAsync(token, link);

        despues.StatusCode.Should().Be(HttpStatusCode.Gone, "al decidir se destruye la llave y ya no hay nada que descifrar");
        (await Spec057Mundo.CodeAsync(despues)).Should().Be("photos_destroyed");
    }

    [Fact]
    public async Task ATamperedOrOtherPersonsLink_IsRefusedWithoutDecrypting_CA_053_F03()
    {
        await using var mundo = await Spec057Mundo.StartAsync(conAzurite: true);
        var verificacion = await mundo.SeedUnderReviewAsync(DateTime.UtcNow.AddHours(-2));
        var (_, token) = await mundo.VerifierAsync();
        var (_, otherToken) = await mundo.VerifierAsync();
        using var abierta = await mundo.OpenAsync(token, verificacion.Id);
        var link = System.Text.Json.JsonElement.Parse(await abierta.Content.ReadAsStringAsync()).GetProperty("fotos")[0].GetProperty("url").GetString()!;

        using var other = await mundo.GetAsync(otherToken, link);
        using var altered = await mundo.GetAsync(token, link.Replace("vence=", "vence=9", StringComparison.Ordinal));

        other.StatusCode.Should().Be(HttpStatusCode.Forbidden, "el enlace es de quien abrió la verificación");
        (await Spec057Mundo.CodeAsync(other)).Should().Be("photo_link_invalid");
        altered.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mundo.AuditOfAsync(verificacion.Id)).Should().NotContain(e => e["evento"] == "verificacion_foto_vista");
    }
}
