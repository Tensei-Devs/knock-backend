using System.Text.Json;
using AwesomeAssertions;
using Knock.Market.Api.Common.Text;
using Xunit;

namespace Knock.UnitTest.Catalog;

/// <summary>
/// Los casos de <c>tests/db-js/nombres-busqueda.json</c> los comprueban esta prueba y la de <c>db/relleno/colonias-geonames.js</c>:
/// la carga de colonias escribe el mismo <c>nombreBusqueda</c> que el servicio (spec 023, enmienda de cobertura nacional, CA-E03).
/// </summary>
public class SearchNameNormalizerScriptParityTests
{
    [Fact]
    public void Matches_The_Cases_Shared_With_The_Load_Script_CA_023_E03()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Knock.slnx")))
        {
            root = root.Parent;
        }

        var cases = JsonSerializer.Deserialize<string[][]>(File.ReadAllText(Path.Combine(root!.FullName, "tests", "db-js", "nombres-busqueda.json")))!;

        cases.Should().NotBeEmpty();
        cases.Select(c => SearchNameNormalizer.Normalize(c[0])).Should().Equal(cases.Select(c => c[1]));
    }
}
