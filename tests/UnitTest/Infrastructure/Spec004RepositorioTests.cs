using AwesomeAssertions;
using Xunit;

namespace Knock.UnitTest.Infrastructure;

/// <summary>
/// Spec 004, CA-03 y CA-06 (R-04, R-07): lectura estática de <c>README.md</c> y de la plantilla del pull request. Que el motivo de verdad se escriba en cada PR
/// lo revisa el líder técnico al fusionar; aquí se comprueba que el repositorio lo pide y que explica cómo compilar y probar.
/// </summary>
public sealed class Spec004RepositorioTests
{
    [Fact]
    public void Readme_ExplainsHowToBuildAndTest_CA_004_03()
    {
        var readme = RepositoryFile.Read("README.md");

        readme.Should().Contain("dotnet build Knock.slnx", "el README explica cómo compilar");
        readme.Should().Contain("dotnet test Knock.slnx", "el README explica cómo probar");
    }

    [Fact]
    public void PullRequestTemplate_AsksTheTechLeadToWriteTheReasonWhenHeApprovesHisOwnPullRequest_CA_004_06()
    {
        var template = RepositoryFile.Read(".github", "PULL_REQUEST_TEMPLATE.md");
        var risks = template[template.IndexOf("## Riesgos y pendientes", StringComparison.Ordinal)..template.IndexOf("## Uso de IA", StringComparison.Ordinal)];

        risks.Should().Contain("Tech Lead", "la regla es del líder técnico");
        risks.Should().Contain("motivo", "debe anotar el motivo");
        risks.Should().Contain("urgente").And.Contain("nadie disponible", "los dos casos que la spec permite");
    }
}
