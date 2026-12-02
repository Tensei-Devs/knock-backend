extern alias MessagingApi;
using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;
using CuentaEliminadaService = MessagingApi::Knock.Messaging.Api.Modules.Cuenta.Services.CuentaEliminadaService;

namespace Knock.IntegrationTest.Conversaciones;

/// <summary>
/// Spec 030, enmienda «persona eliminada» (ELI-C01, CA-E01) y spec 039 (ELI-04): al recibir <c>CuentaEliminada</c> las conversaciones de la persona quedan de solo lectura sin borrar mensajes, sin su nombre, y la otra
/// parte recibe un aviso de texto fijo. MongoDB y Redis reales, Mercado de mentira. Solo datos ficticios.
/// </summary>
public sealed class Spec030PersonaEliminadaTests
{
    [Fact]
    public async Task Conversacion_Con_Una_Persona_Eliminada_Responde_409_Y_Marca_PersonaEliminada_CA_030_E01()
    {
        await using var scenario = await ConversacionesScenario.StartAsync();
        var copy = await scenario.CopyAsync();
        using (var first = await scenario.SendAsync(copy, scenario.Technician, "Antes de eliminar"))
        {
            first.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        await EraseAsync(copy, scenario.Technician);
        await EraseAsync(copy, scenario.Technician);

        using var write = await scenario.SendAsync(copy, scenario.Client, "¿sigues ahí?");
        write.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var problem = JsonDocument.Parse(await write.Content.ReadAsStringAsync());
        problem.RootElement.GetProperty("code").GetString().Should().Be("conversation_closed");
        problem.RootElement.GetProperty("motivoCierre").GetString().Should().Be("cerrada_por_eliminacion");
        (await scenario.MessagesAsync()).Should().HaveCount(1, "los mensajes no se borran");

        using var http = ConversacionesScenario.ClientFor(copy, scenario.Client);
        using var detail = await http.GetAsync(new Uri($"/api/v1/conversaciones/{scenario.ConversationId}", UriKind.Relative));
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = JsonElement.Parse(await detail.Content.ReadAsStringAsync());
        view.GetProperty("personaEliminada").GetBoolean().Should().BeTrue();
        view.GetProperty("estado").GetString().Should().Be("cerrada");
        view.GetProperty("contraparte").GetProperty("nombre").GetString().Should().BeEmpty("el nombre de la persona eliminada ya no se devuelve");
        (await scenario.ConversationAsync()).ToJson().Should().NotContain("Técnico Demo");

        using var list = await http.GetAsync(new Uri("/api/v1/conversaciones", UriKind.Relative));
        var item = JsonElement.Parse(await list.Content.ReadAsStringAsync()).GetProperty("items")[0];
        item.GetProperty("personaEliminada").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task La_Contraparte_Recibe_Un_Solo_Aviso_De_Texto_Fijo_Y_La_Verificacion_Se_Completa_CA_039_E04()
    {
        await using var scenario = await ConversacionesScenario.StartAsync();
        var copy = await scenario.CopyAsync();
        using (var first = await scenario.SendAsync(copy, scenario.Technician, "Hola"))
        {
            first.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        using var scope = copy.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<CuentaEliminadaService>();
        (await service.VerifyAsync(scenario.Technician, CancellationToken.None)).Pendiente.Should().BeTrue("la conversación sigue sin cerrar");

        await service.EraseAsync(scenario.Technician, CancellationToken.None);
        await service.EraseAsync(scenario.Technician, CancellationToken.None);

        (await service.VerifyAsync(scenario.Technician, CancellationToken.None)).Pendiente.Should().BeFalse();
        var notices = await scenario.Database.GetCollection<BsonDocument>("avisos").Find(new BsonDocument("usuarioId", scenario.Client)).ToListAsync();
        var notice = notices.Should().ContainSingle().Which;
        notice["texto"].AsString.Should().Be("El técnico ya no está disponible");
        notice["comoRol"].AsString.Should().Be("cliente");
        notice.ToJson().Should().NotContain("Técnico Demo").And.NotContain(scenario.Technician);
    }

    private static async Task EraseAsync(EnvioFactory copy, string person)
    {
        using var scope = copy.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CuentaEliminadaService>().EraseAsync(person, CancellationToken.None);
    }
}
