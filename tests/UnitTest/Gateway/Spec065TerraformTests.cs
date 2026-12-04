using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Knock.UnitTest.Gateway;

/// <summary>Spec 065, R-12 y CA-10: lectura estática de <c>deploy/apps</c>. El plan se comprueba en <c>deploy/apps/tests/appcheck.tftest.hcl</c>.</summary>
public sealed class Spec065TerraformTests
{
    [Fact]
    public void Solo_El_Interruptor_Pone_Observe_Y_Nace_Apagado_CA_065_10()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Knock.slnx")))
        {
            root = root.Parent;
        }

        var apps = Path.Combine(root!.FullName, "deploy", "apps");
        var variables = File.ReadAllText(Path.Combine(apps, "variables.tf"));
        var main = File.ReadAllText(Path.Combine(apps, "main.tf"));
        var limit = TimeSpan.FromSeconds(1);

        Regex.IsMatch(variables, "variable \"enable_app_check_observe\" \\{[^}]*?type\\s*=\\s*bool\\s+default\\s*=\\s*false", RegexOptions.None, limit)
            .Should().BeTrue();
        variables.Should().Contain("variable \"app_check_project_number\"").And.Contain("variable \"app_check_allowed_app_ids\"");
        // R-14: el único valor además de observe es enforce, y solo con su propio interruptor (apagado por omisión).
        Regex.Matches(main, "AppCheck__Modo\\s*=\\s*var\\.enforce_app_check \\? \"(\\w+)\" : \"(\\w+)\"", RegexOptions.None, limit)
            .Select(match => match.Groups[1].Value + "," + match.Groups[2].Value).Should().Equal("enforce,observe");
        Regex.IsMatch(variables, "variable \"enforce_app_check\" \\{[^}]*?type\\s*=\\s*bool\\s+default\\s*=\\s*false", RegexOptions.None, limit).Should().BeTrue();
        main.Should().Contain("app_check_env = var.enable_app_check_observe ? ");
    }
}
