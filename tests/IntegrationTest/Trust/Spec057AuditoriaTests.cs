extern alias IdentityApi;

using System.Net;
using AwesomeAssertions;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Services;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using Xunit;

namespace Knock.IntegrationTest.Trust;

/// <summary>
/// Spec 057, TC-HU-068-05: cada purga (decisión, vencimiento y baja de cuenta) deja un registro en <c>panel_auditoria</c> con el evento, el recurso y quién la hizo, y sin contenido
/// del documento, HMAC de la CURP, rutas de blob ni llave. MongoDB real, rutas reales del panel y ejecutor real de tareas. Solo datos ficticios.
/// </summary>
public sealed class Spec057AuditoriaTests
{
    /// <summary>Los campos de un registro de auditoría (spec 033 R-23). Cualquier otro sería un dato que no debe ir ahí.</summary>
    private static readonly string[] _camposPermitidos = ["_id", "fecha", "tipo", "evento", "resultado", "ipHmac", "correlationId", "sub", "sid", "permiso", "ruta", "recursoId"];

    [Fact]
    public async Task Auditoria_Sin_Contenido_Del_Documento_TC_HU_068_05()
    {
        await using var mundo = await Spec057Mundo.StartAsync(conAzurite: true);
        var porDecision = await mundo.SeedUnderReviewAsync(DateTime.UtcNow.AddHours(-2));
        var porVencimiento = await mundo.SeedUnderReviewAsync(DateTime.UtcNow.AddDays(-8));
        var porBaja = await mundo.SeedUnderReviewAsync(DateTime.UtcNow.AddHours(-1));
        var (verificador, token) = await mundo.VerifierAsync();

        using var decidida = await mundo.DecideAsync(token, porDecision.Id, "aprobada");
        await mundo.DrainTasksAsync();
        using (var scope = mundo.Host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<PurgaDeVerificacion>().PurgeAccountAsync(porBaja.Sub, CancellationToken.None);
        }

        decidida.StatusCode.Should().Be(HttpStatusCode.OK);
        // La decisión es la purga (spec 053 D-02): su registro es `verificacion_decidida`, con el `sub` de quien decidió.
        await ExpectSingleAsync(mundo, porDecision, "verificacion_decidida", verificador);
        await ExpectSingleAsync(mundo, porVencimiento, "verificacion_purgada", "sistema");
        await ExpectSingleAsync(mundo, porBaja, "verificacion_purgada", "sistema");
    }

    private static async Task ExpectSingleAsync(Spec057Mundo mundo, Spec057Verificacion verificacion, string evento, string sub)
    {
        var entradas = await mundo.AuditOfAsync(verificacion.Id);
        var entrada = entradas.Should().ContainSingle(e => e["evento"] == evento, $"una purga deja un registro {evento}").Subject;
        entrada["recursoId"].AsString.Should().Be(verificacion.Id.ToString());
        entrada["sub"].AsString.Should().Be(sub);
        entrada["tipo"].AsString.Should().Be("accion");
        entrada.Names.Should().BeSubsetOf(_camposPermitidos);

        var texto = entradas.ToJson();
        texto.Should().NotContain(verificacion.CurpHmac, "el HMAC de la CURP no va en la auditoría");
        texto.Should().NotContain(verificacion.Llave.Value, "la llave no va en la auditoría");
        texto.Should().NotContain(verificacion.Sub, "la persona sobre la que se actúa solo va por el identificador del recurso");
        texto.Should().NotContainAny(Spec057Mundo.Tipos.Select(tipo => FotoVerificacionStore.BlobName(verificacion.Id, tipo)), "las rutas de blob no van en la auditoría");
        texto.Should().NotContainAny(verificacion.Fotos.Values.Select(Convert.ToBase64String), "el contenido del documento no va en la auditoría");
        texto.Should().NotContainEquivalentOf("curp");
    }
}
