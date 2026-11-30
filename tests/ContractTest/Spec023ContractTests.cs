namespace Knock.ContractTest;

/// <summary>Spec 023, enmienda 2026-11-27 (CA-E01): el listado general de colonias no se construye y ningún contrato publicado lo declara.</summary>
public sealed class Spec023ContractTests
{
    [Theory]
    [InlineData("openapi.v1.json")]
    [InlineData("openapi.publico.v1.json")]
    [InlineData("openapi.identity.v1.json")]
    [InlineData("openapi.messaging.v1.json")]
    public void El_Contrato_No_Declara_El_Listado_De_Colonias_CA_023_E01(string file)
    {
        using var document = OpenApiDocs.Load(file);
        var paths = document.RootElement.GetProperty("paths").EnumerateObject().Select(path => path.Name.TrimEnd('/')).ToList();

        Assert.NotEmpty(paths);
        Assert.DoesNotContain(paths, path => path.EndsWith("/colonias", StringComparison.OrdinalIgnoreCase));
    }
}
