namespace Knock.ContractTest;

/// <summary>Spec 067 (CA-11): la ruta declara sus respuestas en el contrato de Mercado y la puerta de entrada la enruta con sesión.</summary>
public sealed class Spec067ContractTests
{
    [Fact]
    public void Ruta_Declara_Sus_Respuestas_CA_067_11()
    {
        using var document = OpenApiDocs.Load("openapi.v1.json");
        var operation = document.RootElement.GetProperty("paths").GetProperty("/api/v{version}/asistente/sugerencia-oficio").GetProperty("post");
        var responses = operation.GetProperty("responses");

        Assert.True(responses.TryGetProperty("200", out _), "POST sugerencia-oficio debe declarar 200.");
        foreach (var code in new[] { "400", "401", "404", "413", "422", "429" })
        {
            Assert.True(responses.GetProperty(code).GetProperty("content").TryGetProperty("application/problem+json", out _), $"{code} debe ser ProblemDetails.");
        }

        foreach (var field in new[] { "archivoId", "texto", "consentimientoAnalisisFoto" })
        {
            Assert.True(document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("SugerenciaOficioBody").GetProperty("properties").TryGetProperty(field, out _), field);
        }
    }
}
