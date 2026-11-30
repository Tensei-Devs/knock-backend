using System.Net;
using AwesomeAssertions;
using Azure.Storage.Blobs;
using Azure.Storage.Sas;
using Xunit;

namespace Knock.IntegrationTest.Trust;

/// <summary>
/// Spec 057, TC-HU-068-09: la purga alcanza la cuarentena, el definitivo y los enlaces ya emitidos. Azurite real; Azurite no firma SAS de delegación, así que el enlace de 5 minutos
/// «ya emitido» es un SAS de lectura firmado con la cuenta de desarrollo del emulador sobre el mismo blob (lo que importa es que el blob al que apunta ya no existe). Solo datos ficticios.
/// </summary>
public sealed class Spec057CopiasTests
{
    [Fact]
    public async Task Purga_Alcanza_Cuarentena_Definitivo_Y_Enlaces_TC_HU_068_09()
    {
        await using var mundo = await Spec057Mundo.StartAsync(conAzurite: true);
        var verificacion = await mundo.SeedUnderReviewAsync(DateTime.UtcNow.AddDays(-8));
        var nombre = $"{verificacion.Id}/selfie";
        // Una segunda subida por el enlace de subida que seguía vigente deja un blob en cuarentena que nadie confirmó.
        await mundo.Azurite!.Container(Spec057Mundo.Cuarentena).GetBlobClient(nombre).UploadAsync(BinaryData.FromBytes([0xFF, 0xD8, 0xFF, 0x01]));
        var enlace = new BlobClient(mundo.Azurite.ConnectionString, Spec057Mundo.Definitivo, nombre).GenerateSasUri(BlobSasPermissions.Read, DateTimeOffset.UtcNow.AddMinutes(5));
        using var http = new HttpClient();
        using (var antes = await http.GetAsync(enlace))
        {
            antes.StatusCode.Should().Be(HttpStatusCode.OK, "el enlace emitido sirve antes de la purga");
        }

        (await mundo.BlobsOfAsync(Spec057Mundo.Cuarentena, verificacion.Id)).Should().Equal(nombre);
        var (_, token) = await mundo.VerifierAsync();

        await mundo.DrainTasksAsync();

        (await mundo.BlobsOfAsync(Spec057Mundo.Cuarentena, verificacion.Id)).Should().BeEmpty("la purga recorre la cuarentena");
        (await mundo.BlobsOfAsync(Spec057Mundo.Definitivo, verificacion.Id)).Should().BeEmpty("y el contenedor definitivo");
        using var despues = await http.GetAsync(enlace);
        despues.StatusCode.Should().Be(HttpStatusCode.NotFound, "el enlace emitido ya no lleva a nada");
        using var abierta = await mundo.OpenAsync(token, verificacion.Id);
        abierta.StatusCode.Should().Be(HttpStatusCode.Gone);
        (await Spec057Mundo.CodeAsync(abierta)).Should().Be("photos_destroyed");
    }
}
