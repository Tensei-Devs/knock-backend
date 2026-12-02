using System.Net;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Identity;

/// <summary>
/// Spec 043, enmienda del 2026-12-01 (REP-IA-01 a REP-IA-03, CA-E04 a CA-E06): reportar una respuesta del asistente con <c>referencia.tipo = respuesta_asistente</c>, sin persona reportada, con MongoDB y Redis
/// reales. Solo datos ficticios; las corre el CI.
/// </summary>
public sealed class Spec043RespuestaAsistenteTests
{
    private const string _reports = "/api/v1/reportes";
    private const string _answer = "Respuesta ficticia del asistente con un consejo dudoso.";

    private static object Body(string? text = _answer, string reason = "ofensiva", string? description = null, string? reported = null, string function = "asistente") => new
    {
        reportadoId = reported,
        motivo = reason,
        descripcion = description,
        referencia = new { tipo = "respuesta_asistente", texto = text, funcion = function },
    };

    [Fact]
    public async Task Reportar_Una_Respuesta_Del_Asistente_Responde_201_Y_Queda_Abierto_Sin_Persona_Reportada_CA_043_E04()
    {
        await using var host = await SafetyHost.StartAsync();

        using var response = await host.PostJsonAsync(_reports, host.Caller, Body());

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await SafetyHost.ReadAsync(response);
        json.GetProperty("estado").GetString().Should().Be("abierto");
        json.TryGetProperty("avisoEmergencia", out _).Should().BeFalse("el aviso del 911 no aplica a este tipo");
        var saved = await host.Reports.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
        saved["reportaId"].AsString.Should().Be(host.Caller);
        saved.Contains("reportadoId").Should().BeFalse("no hay persona reportada");
        saved["motivo"].AsString.Should().Be("ofensiva");
        saved["referencia"].AsBsonDocument["tipo"].AsString.Should().Be("respuesta_asistente");
        saved["referencia"].AsBsonDocument["texto"].AsString.Should().Be(_answer);
        saved["referencia"].AsBsonDocument["funcion"].AsString.Should().Be("asistente");
        host.Moderator.Calls.Should().Be(0, "sin descripción no hay nada que moderar");
    }

    [Fact]
    public async Task La_Descripcion_Opcional_Se_Modera_Y_Los_Cuatro_Motivos_Valen_CA_043_E04()
    {
        await using var host = await SafetyHost.StartAsync();

        foreach (var reason in new[] { "ofensiva", "peligrosa", "incorrecta", "otro" })
        {
            using var response = await host.PostJsonAsync(_reports, host.Caller, Body(reason: reason, description: "No me parece correcta."));
            response.StatusCode.Should().Be(HttpStatusCode.Created, reason);
        }

        host.Moderator.Calls.Should().Be(4);
    }

    [Fact]
    public async Task Con_ReportadoId_O_Con_Texto_De_0_O_4001_Caracteres_O_Motivo_Ajeno_Responde_422_Sin_Repetir_El_Valor_CA_043_E05()
    {
        await using var host = await SafetyHost.StartAsync();
        var reported = await host.SeedUserAsync("Demo Reportado");
        var secret = "secreto-" + Guid.NewGuid().ToString("N");
        var cases = new (object Body, string Field)[]
        {
            (Body(reported: reported), "reportadoId"),
            (Body(text: string.Empty), "referencia.texto"),
            (Body(text: new string('a', 4001)), "referencia.texto"),
            (Body(reason: "acoso"), "motivo"),
            (Body(function: secret), "referencia.funcion"),
        };

        foreach (var (body, field) in cases)
        {
            using var response = await host.PostJsonAsync(_reports, host.Caller, body);
            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, field);
            var raw = await response.Content.ReadAsStringAsync();
            System.Text.Json.JsonElement.Parse(raw).GetProperty("errors").TryGetProperty(field, out _).Should().BeTrue(field);
            raw.Should().NotContain(secret).And.NotContain(reported).And.NotContain(new string('a', 100));
        }

        (await host.CountReportsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Un_Texto_De_4000_Caracteres_Cabe_Y_Los_Registros_No_Lo_Contienen_CA_043_E06()
    {
        await using var host = await SafetyHost.StartAsync();
        var marker = "marcador-privado-" + Guid.NewGuid().ToString("N");
        var longText = marker + new string('x', 3900);

        HttpStatusCode? status = null;
        var logs = await ConsoleCapture.RunAsync(async () =>
        {
            using var response = await host.PostJsonAsync(_reports, host.Caller, Body(text: longText, description: "Descripción con " + marker));
            status = response.StatusCode;
        });

        status.Should().Be(HttpStatusCode.Created);
        logs.Should().NotBeNullOrWhiteSpace();
        logs.Should().NotContain(marker);
    }
}
