using AwesomeAssertions;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Trust;

/// <summary>
/// Spec 057, TC-HU-068-04: dos hosts de Identidad sobre la misma base de MongoDB, cada uno con su ejecutor real de tareas (spec 054), purgan las verificaciones vencidas una sola vez.
/// Sin Blob real: el borrado de blobs no cambia la carrera, que se decide en la base. Solo datos ficticios.
/// </summary>
public sealed class Spec057ConcurrenciaTests
{
    private const int _vencidas = 6;

    [Fact]
    public async Task Dos_Instancias_Purgan_Una_Sola_Vez_TC_HU_068_04()
    {
        await using var primera = await Spec057Mundo.StartAsync(conAzurite: false);
        await using var segunda = await Spec057Mundo.StartAsync(conAzurite: false, baseCompartida: primera.Host.DatabaseName);
        var verificaciones = new List<Spec057Verificacion>();
        for (var indice = 0; indice < _vencidas; indice++)
        {
            verificaciones.Add(await primera.SeedUnderReviewAsync(DateTime.UtcNow.AddDays(-8).AddMinutes(indice)));
        }

        await Task.WhenAll(primera.DrainTasksAsync(), segunda.DrainTasksAsync());

        var filtro = Builders<BsonDocument>.Filter;
        (await primera.Tareas.CountDocumentsAsync(filtro.Eq("tipo", "BorrarFotosDeVerificacion") & filtro.Eq("estado", "hecha"))).Should().Be(_vencidas);
        foreach (var verificacion in verificaciones)
        {
            var guardada = await segunda.StoredAsync(verificacion.Id);
            guardada["estado"].AsString.Should().Be("sin_verificar");
            guardada["razonPurga"].AsString.Should().Be("vencida");
            (await primera.PhotosDeletedEventsAsync(verificacion.Id)).Should().Be(1, "un solo evento por verificación");
            (await primera.AuditOfAsync(verificacion.Id)).Where(entrada => entrada["evento"] == "verificacion_purgada")
                .Should().ContainSingle("un solo registro de auditoría por verificación");
        }
    }
}
