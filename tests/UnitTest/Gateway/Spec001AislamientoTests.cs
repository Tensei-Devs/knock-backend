using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Knock.UnitTest.Gateway;

/// <summary>
/// Spec 001, R-02 y CA-04: los servicios internos no tienen ingreso externo y la puerta no publica sus rutas internas. Lectura estática de <c>deploy/</c> y de la
/// configuración del gateway; el acceso real desde fuera de la red desplegada no se prueba aquí.
/// </summary>
public sealed class Spec001AislamientoTests
{
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(1);

    [Fact]
    public void Solo_El_Gateway_Tiene_Ingreso_Externo_CA_001_04()
    {
        var main = Read("deploy", "apps", "main.tf");

        var ingress = Regex.Matches(main, "^    (\\w+) = \\{\\r?\\n      external = (true|false)", RegexOptions.Multiline, _limit)
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

        ingress.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["gateway"] = "true",
            ["identity"] = "false",
            ["market"] = "false",
            ["messaging"] = "false",
        });
        Regex.Matches(main, "ingress_external\\s*=\\s*(\\S+)", RegexOptions.None, _limit)
            .Select(match => match.Groups[1].Value).Should().Equal(["each.value.external"], "ningún otro módulo (Redis incluido) abre ingreso externo");
        Regex.IsMatch(Read("deploy", "modules", "service", "variables.tf"), "variable \"ingress_external\" \\{[^}]*?default\\s*=\\s*false", RegexOptions.None, _limit)
            .Should().BeTrue("sin pedirlo, un servicio nace interno");
        Read("deploy", "modules", "service", "main.tf").Should().Contain("external_enabled = var.ingress_external");
    }

    [Fact]
    public void La_Puerta_No_Publica_Rutas_Internas_CA_001_04()
    {
        using var settings = JsonDocument.Parse(Read("src", "Knock.Gateway", "appsettings.json"), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        var paths = settings.RootElement.GetProperty("ReverseProxy").GetProperty("Routes").EnumerateObject()
            .Select(route => route.Value.GetProperty("Match").GetProperty("Path").GetString()!).ToList();

        paths.Should().NotBeEmpty();
        paths.Should().NotContain(path => path.Contains("intern", StringComparison.OrdinalIgnoreCase));
        paths.Should().NotContain(path => Regex.IsMatch(path, "^(/api(/v1)?)?/\\{\\*\\*", RegexOptions.None, _limit), "una ruta comodín en la raíz publicaría las internas");
    }

    private static string Read(params string[] parts)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Knock.slnx")))
        {
            root = root.Parent;
        }

        return File.ReadAllText(Path.Combine([root!.FullName, .. parts]));
    }
}
