using System.Text.Json;
using AwesomeAssertions;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>
/// Spec 015, enmiendas 2026-11-29 (versión 1.1) y 2026-12-01 (versión 1.2 del aviso): las tres versiones del aviso que registra Identidad van juntas y son las de la página publicada y la app.
/// </summary>
public class Spec015VersionDelAvisoTests
{
    [Theory]
    [InlineData("Consentimientos", "AvisoPrivacidad", "1.2")]
    [InlineData("Consentimientos", "Opcionales", "1.2")]
    [InlineData("Verificacion", "AvisoVersion", "1.2")]
    [InlineData("Consentimientos", "Terminos", "1.0")]
    public void Version_Configurada_CA_015_E01(string section, string key, string expected)
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Knock.Identity.Api", "appsettings.json")));

        settings.RootElement.GetProperty(section).GetProperty(key).GetString().Should().Be(expected);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Knock.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Knock.slnx was not found above the test output directory.");
    }
}
