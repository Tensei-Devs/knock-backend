namespace Knock.ContractTest;

/// <summary>Spec 052, R-E01 (enmienda 2026-11-30): el texto de la conversación solo existe en el contrato de Mensajería, nunca en el público.</summary>
public sealed class Spec052ContractTests
{
    private const string _internal = "/api/v{version}/interno/conversaciones/{conversacionId}/texto";

    [Fact]
    public void TextRouteIsDeclaredInMessaging_CA_052_E03()
    {
        using var document = OpenApiDocs.Load("openapi.messaging.v1.json");
        var responses = document.RootElement.GetProperty("paths").GetProperty(_internal).GetProperty("get").GetProperty("responses");
        foreach (var status in new[] { "200", "401", "403", "404" })
        {
            Assert.True(responses.TryGetProperty(status, out _), $"debe declarar {status}.");
        }
    }

    [Theory]
    [InlineData("openapi.publico.v1.json")]
    [InlineData("openapi.v1.json")]
    public void TextRouteIsNotPublished_CA_052_E03(string contract)
    {
        using var document = OpenApiDocs.Load(contract);
        Assert.False(document.RootElement.GetProperty("paths").TryGetProperty(_internal, out _));
    }
}
