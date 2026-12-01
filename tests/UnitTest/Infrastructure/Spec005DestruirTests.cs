using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Knock.UnitTest.Infrastructure;

/// <summary>
/// Spec 005, CA-03 (R-07): el clúster gratuito de DocumentDB vive solo en <c>deploy/database</c>, con su propio estado y <c>prevent_destroy</c>, y ni
/// <c>infra</c> ni <c>apps</c> (los directorios que destruyen los pasos de eliminar y destruir) lo declaran. Es una lectura estática: el paso de destruir real
/// contra Azure lo corre una persona.
/// </summary>
public sealed class Spec005DestruirTests
{
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(1);

    [Fact]
    public void TheFreeClusterIsOnlyImportedAndCannotBeDestroyed_CA_005_03()
    {
        var database = RepositoryFile.Read("deploy", "database", "main.tf");

        var cluster = database[database.IndexOf("resource \"azurerm_mongo_cluster\" \"free\"", StringComparison.Ordinal)..];
        Regex.IsMatch(cluster, @"lifecycle\s*\{[^}]*prevent_destroy\s*=\s*true", RegexOptions.Singleline, _limit).Should().BeTrue();
        database.Should().Contain("import {", "el clúster solo se importa");
    }

    [Theory]
    [InlineData("infra")]
    [InlineData("apps")]
    public void TheDirectoriesThatAreDestroyedDoNotDeclareTheCluster_CA_005_03(string directory)
    {
        var main = RepositoryFile.Read("deploy", directory, "main.tf");

        main.Should().NotContain("azurerm_mongo_cluster", "destruir este directorio no debe poder tocar el clúster");
    }

    [Fact]
    public void TheAllInOneScriptNeverRunsDestroy_CA_005_03()
    {
        RepositoryFile.Read("deploy", "up.sh").Should().NotContainEquivalentOf("terraform destroy");
    }
}
