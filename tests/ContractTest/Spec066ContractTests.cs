using System.Text.Json;

namespace Knock.ContractTest;

/// <summary>Spec 066, CA-14. Las rutas públicas se declaran en Identidad y el gateway. La resolución de contraparte pertenece solo a Mensajería.</summary>
public sealed class Spec066ContractTests
{
    private const string _internal = "/api/v{version}/interno/conversaciones/{conversacionId}/contraparte";

    [Theory]
    [InlineData("openapi.identity.v1.json")]
    [InlineData("openapi.publico.v1.json")]
    public void PublicOperationsDeclareResponses_CA_066_14(string contract)
    {
        using var document = OpenApiDocs.Load(contract);
        var paths = document.RootElement.GetProperty("paths");
        AssertResponses(paths, "/api/v{version}/me/bloqueos/conversaciones/{conversacionId}", "post", "201", "401", "404", "409", "422", "429", "503");
        AssertResponses(paths, "/api/v{version}/me/bloqueos/conversaciones", "get", "200", "400", "401", "422", "429");
        AssertResponses(paths, "/api/v{version}/me/bloqueos/{bloqueoId}", "delete", "204", "401", "404", "422", "429");
        Assert.False(paths.TryGetProperty(_internal, out _));
        var blockedPerson = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("BlockedPerson").GetProperty("properties");
        Assert.True(blockedPerson.TryGetProperty("bloqueoId", out _));
    }

    [Fact]
    public void CounterpartIsDeclaredOnlyInMessaging_CA_066_14()
    {
        using var document = OpenApiDocs.Load("openapi.messaging.v1.json");
        AssertResponses(document.RootElement.GetProperty("paths"), _internal, "get", "200", "401", "403", "404");
    }

    private static void AssertResponses(JsonElement paths, string path, string method, params string[] statuses)
    {
        var responses = paths.GetProperty(path).GetProperty(method).GetProperty("responses");
        foreach (var status in statuses)
        {
            Assert.True(responses.TryGetProperty(status, out _), $"{method} {path} debe declarar {status}.");
        }
    }
}
