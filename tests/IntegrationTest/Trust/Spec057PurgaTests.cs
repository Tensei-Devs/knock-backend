extern alias IdentityApi;

using System.Net;
using AwesomeAssertions;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Knock.IntegrationTest.Trust;

/// <summary>
/// Spec 057, TC-HU-068-01: la decisión del panel, por su ruta real, destruye la llave y las fotos. MongoDB real y Azurite real con el almacén de producción; la verificación se siembra con
/// fotos cifradas de verdad. Solo datos ficticios.
/// </summary>
public sealed class Spec057PurgaTests
{
    [Theory]
    [InlineData("aprobada", "verificada")]
    [InlineData("rechazada", "no_verificada")]
    public async Task Decision_Destruye_Llave_Y_Fotos_TC_HU_068_01(string decision, string estadoFinal)
    {
        await using var mundo = await Spec057Mundo.StartAsync(conAzurite: true);
        var verificacion = await mundo.SeedUnderReviewAsync(DateTime.UtcNow.AddHours(-2));
        var fotos = mundo.Host.Services.GetRequiredService<FotoVerificacionStore>();
        (await fotos.ReadDecryptedAsync(verificacion.Id, "selfie", verificacion.Llave, CancellationToken.None))
            .Should().Equal(verificacion.Fotos["selfie"], "antes de decidir la foto se puede descifrar (la prueba no pasa por estar vacía)");
        var (_, token) = await mundo.VerifierAsync();

        using var decidida = await mundo.DecideAsync(token, verificacion.Id, decision);

        decidida.StatusCode.Should().Be(HttpStatusCode.OK);
        var guardada = await mundo.StoredAsync(verificacion.Id);
        guardada["estado"].AsString.Should().Be(estadoFinal);
        guardada["llaveEnvuelta"].IsBsonNull.Should().BeTrue("la llave envuelta se destruye al decidir");
        guardada["llaveKekVersion"].IsBsonNull.Should().BeTrue();
        guardada["purgadaEn"].ToUniversalTime().Should().Be(guardada["decididoEn"].ToUniversalTime(), "la llave se destruye en la misma escritura que el estado");
        guardada["razonPurga"].AsString.Should().Be("decidida");
        guardada["fotos"].AsBsonArray.Should().HaveCount(2).And.OnlyContain(foto => foto["estado"] == "borrada" && foto["blob"].IsBsonNull);
        (await mundo.BlobsOfAsync(Spec057Mundo.Definitivo, verificacion.Id)).Should().BeEmpty("los blobs cifrados se borran");
        (await mundo.BlobsOfAsync(Spec057Mundo.Cuarentena, verificacion.Id)).Should().BeEmpty();
        foreach (var tipo in Spec057Mundo.Tipos)
        {
            (await fotos.ReadDecryptedAsync(verificacion.Id, tipo, verificacion.Llave, CancellationToken.None))
                .Should().BeNull("ni con la llave envuelta de antes queda algo que descifrar");
        }

        using var abierta = await mundo.OpenAsync(token, verificacion.Id);
        abierta.StatusCode.Should().Be(HttpStatusCode.Gone, "ya no se puede pedir un enlace de descarga");
        (await Spec057Mundo.CodeAsync(abierta)).Should().Be("photos_destroyed");
    }
}
