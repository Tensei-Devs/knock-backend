using System.Text.Json;
using AwesomeAssertions;
using Xunit;

namespace Knock.ArchitectureTest;

/// <summary>
/// KNOCK-288 (spec 019 y spec 008): la configuración de MCP no abre otro acceso a Jira ni permite escribir,
/// y el compilador trata la complejidad como error. Solo lee archivos del repositorio.
/// </summary>
public sealed class Spec019McpConfiguracionTests
{
    private const string _atlassianUrl = "https://mcp.atlassian.com/v2/mcp";

    private static readonly string[] _writeTools =
    [
        "addCommentToJiraIssue", "addWorklogToJiraIssue", "createJiraIssue", "editJiraIssue", "transitionJiraIssue",
        "createIssueLink", "createConfluencePage", "createConfluenceFooterComment", "createConfluenceInlineComment",
        "updateConfluencePage", "createCompassComponent", "createCompassComponentRelationship",
        "createCompassCustomFieldDefinition", "addTeamworkGraphContext",
    ];

    private static readonly char[] _urlSeparators = ['"', '\'', ' ', '\n', '\r', ',', ']'];

    private static readonly string[] _secretMarkers = ["headers", "Authorization", "bearer_token", "env", "token", "apiKey"];

    [Theory]
    [InlineData(".mcp.json")]
    [InlineData(".vscode/mcp.json")]
    [InlineData("opencode.json")]
    [InlineData(".codex/config.toml")]
    public void McpConfiguration_HasNoAlternativeAccessToJira_ApartFromTheOAuthServer_CA_019_02(string file)
    {
        var text = Read(file);
        var atlassian = text.Contains("[mcp_servers.atlassian]", StringComparison.Ordinal)
            ? text[text.IndexOf("[mcp_servers.atlassian]", StringComparison.Ordinal)..]
            : text;

        atlassian.Should().Contain(_atlassianUrl);
        foreach (var marker in _secretMarkers)
        {
            atlassian.Should().NotContainEquivalentOf($"\"{marker}\"").And.NotContainEquivalentOf($"{marker} =");
        }

        // Una sola dirección remota: ningún otro servidor ni acceso paralelo a Jira.
        UrlsOf(text).Where(u => u.Contains("atlassian", StringComparison.OrdinalIgnoreCase) || u.Contains("jira", StringComparison.OrdinalIgnoreCase))
            .Distinct().Should().BeEquivalentTo(_atlassianUrl);
    }

    [Fact]
    public void OpenCodeAndCodex_DenyEveryWriteTool_AndAllowOnlyReads_CA_019_03()
    {
        using var opencode = JsonDocument.Parse(Read("opencode.json"));
        var permission = opencode.RootElement.GetProperty("permission");
        var codex = Read(".codex/config.toml");
        var enabled = codex.Split('\n').Single(l => l.StartsWith("enabled_tools", StringComparison.Ordinal));
        var disabled = codex.Split('\n').Single(l => l.StartsWith("disabled_tools", StringComparison.Ordinal));

        foreach (var tool in _writeTools)
        {
            permission.GetProperty($"atlassian_{tool}").GetString().Should().Be("deny", tool);
            disabled.Should().Contain($"\"{tool}\"");
            enabled.Should().NotContain($"\"{tool}\"");
        }

        permission.GetProperty("atlassian_*").GetString().Should().Be("ask");
    }

    private static readonly string[] _agentConfigurations = [".mcp.json", ".vscode/mcp.json", "opencode.json", ".codex/config.toml"];

    [Fact]
    public void EveryAgentConfiguration_PointsToTheSameAtlassianServer_CA_019_05()
    {
        var urls = _agentConfigurations.Select(file => UrlsOf(Read(file)).Single(u => u.Contains("atlassian.com", StringComparison.Ordinal)));

        urls.Should().AllBeEquivalentTo(_atlassianUrl);
    }

    [Fact]
    public void Build_TreatsWarningsAsErrors_AndCognitiveComplexityIsAnError_CA_008_01()
    {
        var props = Read("Directory.Build.props");
        var editorConfig = Read(".editorconfig");

        props.Should().Contain("<TreatWarningsAsErrors>true</TreatWarningsAsErrors>").And.Contain("<AnalysisMode>All</AnalysisMode>");
        props.Should().Contain("SonarAnalyzer.CSharp");
        editorConfig.Should().Contain("dotnet_diagnostic.S3776.severity = error");
    }

    private static IEnumerable<string> UrlsOf(string text) =>
        text.Split(_urlSeparators, StringSplitOptions.RemoveEmptyEntries)
            .Where(token => token.StartsWith("https://", StringComparison.Ordinal) || token.StartsWith("http://", StringComparison.Ordinal));

    private static string Read(string relative)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Knock.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Knock.slnx was not found above the test output directory.");
        return File.ReadAllText(Path.Combine(root, relative));
    }
}
