using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Knock.UnitTest.Infrastructure;

/// <summary>
/// Spec 019, CA-04 (R-05): cada servidor MCP configurado en el repositorio está en <c>docs/mcp.md</c>. Es la comprobación automática de lo que la revisión del PR
/// pide a mano; no prueba los permisos de las herramientas (CA-03) ni el inicio de sesión (CA-02 y CA-05), que dependen de cada agente y de OAuth.
/// </summary>
public sealed class Spec019McpTests
{
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(1);

    [Fact]
    public void EveryConfiguredMcpServerIsListedInTheMcpDocument_CA_019_04()
    {
        var configured = ServersOf([".mcp.json"], "mcpServers")
            .Concat(ServersOf([".vscode", "mcp.json"], "servers"))
            .Concat(ServersOf(["opencode.json"], "mcp"))
            .Concat(CodexServers())
            .ToList();
        var document = RepositoryFile.Read("docs", "mcp.md");

        configured.Should().NotBeEmpty("la configuración de MCP del repositorio declara al menos el servidor de Atlassian");
        foreach (var server in configured.Distinct())
        {
            document.Should().Contain($"`{server}`", $"el servidor «{server}» debe estar en docs/mcp.md (R-05)");
        }
    }

    private static IEnumerable<string> ServersOf(string[] path, string property)
    {
        using var json = JsonDocument.Parse(RepositoryFile.Read(path));
        return json.RootElement.TryGetProperty(property, out var servers)
            ? [.. servers.EnumerateObject().Select(server => server.Name)]
            : [];
    }

    private static IEnumerable<string> CodexServers() =>
        Regex.Matches(RepositoryFile.Read(".codex", "config.toml"), @"^\[mcp_servers\.([A-Za-z0-9_-]+)\]", RegexOptions.Multiline, _limit)
            .Select(match => match.Groups[1].Value);
}
