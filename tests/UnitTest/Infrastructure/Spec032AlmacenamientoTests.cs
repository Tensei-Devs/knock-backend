using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Knock.UnitTest.Infrastructure;

/// <summary>
/// Spec 032, CA-07 y CA-08, y spec 013, CA-03 (R-01, R-02): lectura estática del módulo compartido de Terraform. La cuenta privada no admite lectura anónima ni
/// llave compartida y todos sus contenedores son privados; el contenedor público solo permite leer un blob por su nombre, sin listado. Que Azure rechace de verdad la
/// petición anónima lo comprueba <c>terraform test</c> en <c>deploy/modules/shared</c> y la persona que despliega; el CI no corre Terraform.
/// </summary>
public sealed class Spec032AlmacenamientoTests
{
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(1);

    private static string Main => RepositoryFile.Read("deploy", "modules", "shared", "main.tf");

    private static string Resource(string type, string name)
    {
        var match = Regex.Match(Main, "^resource \"" + type + "\" \"" + name + "\" " + @"\{.*?^\}", RegexOptions.Multiline | RegexOptions.Singleline, _limit);
        match.Success.Should().BeTrue($"debe existir {type}.{name}");
        return match.Value;
    }

    [Fact]
    public void ThePrivateAccountRejectsAnonymousReadsAndSharedKeys_CA_013_03_CA_032_08()
    {
        var account = Resource("azurerm_storage_account", "files");

        Regex.IsMatch(account, @"allow_nested_items_to_be_public\s*=\s*false", RegexOptions.None, _limit).Should().BeTrue("sin lectura anónima");
        Regex.IsMatch(account, @"shared_access_key_enabled\s*=\s*false", RegexOptions.None, _limit).Should().BeTrue("sin llave compartida: solo Entra ID o SAS de delegación");
        Regex.IsMatch(account, @"https_traffic_only_enabled\s*=\s*true", RegexOptions.None, _limit).Should().BeTrue();
    }

    [Fact]
    public void EveryContainerOfThePrivateAccountIsPrivate_CA_013_03_CA_032_08()
    {
        var containers = Resource("azurerm_storage_container", "private");

        containers.Should().Contain("azurerm_storage_account.files.id", "los contenedores privados viven en la cuenta privada");
        Regex.IsMatch(containers, "container_access_type\\s*=\\s*\"private\"", RegexOptions.None, _limit).Should().BeTrue();
        containers.Should().Contain("\"imagenes-cuarentena\"").And.Contain("\"cuarentena\"").And.Contain("\"archivos\"", "cuarentena y verificación son contenedores privados");
    }

    [Fact]
    public void ThePublicContainerOnlyAllowsReadingABlobByNameWithoutListing_CA_032_07()
    {
        var container = Resource("azurerm_storage_container", "public_images");

        Regex.IsMatch(container, "container_access_type\\s*=\\s*\"blob\"", RegexOptions.None, _limit).Should().BeTrue("«blob» permite leer por nombre; «container» permitiría listar");
        container.Should().Contain("azurerm_storage_account.public_images.id");
    }

    [Fact]
    public void NoContainerAnywhereAllowsAnonymousListing_CA_032_07()
    {
        Regex.IsMatch(Main, "container_access_type\\s*=\\s*\"container\"", RegexOptions.None, _limit).Should().BeFalse();
    }
}
