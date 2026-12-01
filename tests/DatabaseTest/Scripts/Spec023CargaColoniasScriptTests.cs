using System.Security.Cryptography;
using AwesomeAssertions;
using Knock.DatabaseTest.Support;
using Knock.IntegrationTest.Support;
using Knock.Market.Api.Common.Text;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.DatabaseTest.Scripts;

/// <summary>
/// <c>db/relleno/colonias-geonames.js</c> (spec 023, enmienda de cobertura nacional) con <c>mongosh</c> real contra documentdb-local: la
/// simulación no escribe, al aplicar solo inserta lo que falta sin tocar lo existente y repetirlo no cambia nada. Solo datos ficticios.
/// </summary>
public sealed class Spec023CargaColoniasScriptTests
{
    private const string _script = MongoToolsContainer.DbDirectory + "/relleno/colonias-geonames.js";
    private const string _data = "/tmp/colonias-prueba.tsv";

    [Fact]
    public async Task Simula_Inserta_Solo_Lo_Que_Falta_Y_Es_Idempotente_CA_023_E02()
    {
        var documentDb = await DocumentDbFixture.SharedAsync();
        var database = "s023_colonias_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6));
        using var client = new MongoClient(documentDb.ConnectionString);
        var colonias = client.GetDatabase(database).GetCollection<BsonDocument>("colonias");
        var existing = new BsonDocument
        {
            ["_id"] = ObjectId.GenerateNewId(),
            ["nombre"] = "Centro Ficticio",
            ["nombreBusqueda"] = "CENTRO FICTICIO",
            ["cp"] = "00001",
            ["municipio"] = "Municipio Ficticio",
            ["piloto"] = true,
            ["version"] = 3,
        };
        try
        {
            await colonias.InsertOneAsync(existing);
            await using var tools = await MongoToolsContainer.StartAsync(documentDb, new Dictionary<string, string>
            {
                ["KNOCK_DB_MARKET"] = database,
                ["KNOCK_GEONAMES_ARCHIVO"] = _data,
            });
            var written = await tools.RunAsync("sh", "-c",
                $"printf '00001\tCENTRO  FICTICIO\tMunicipio Ficticio\t19.4\t-99.1\n00001\tNiños Héroes\tMunicipio Ficticio\t19.41\t-99.11\n' > {_data}");
            written.ExitCode.Should().Be(0, written.Output);

            var dryRun = await tools.RunAsync("mongosh", "--nodb", "--quiet", "--file", _script);
            var afterDryRun = await colonias.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
            var applied = await tools.RunAsync("sh", "-c", $"KNOCK_APLICAR=si mongosh --nodb --quiet --file {_script}");
            var again = await tools.RunAsync("sh", "-c", $"KNOCK_APLICAR=si mongosh --nodb --quiet --file {_script}");

            dryRun.ExitCode.Should().Be(0, dryRun.Output);
            dryRun.Output.Should().Contain("SIMULACIÓN").And.Contain("Por insertar: 1");
            afterDryRun.Should().Be(1, "la simulación no escribe");
            applied.ExitCode.Should().Be(0, applied.Output);
            applied.Output.Should().Contain("Insertadas: 1");
            again.Output.Should().Contain("Por insertar: 0").And.Contain("Insertadas: 0");

            var stored = await colonias.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
            stored.Should().HaveCount(2);
            stored.Should().ContainSingle(d => d["_id"] == existing["_id"]).Which.Should().Equal(existing);
            var inserted = stored.Single(d => d["_id"] != existing["_id"]);
            inserted["nombreBusqueda"].AsString.Should().Be(SearchNameNormalizer.Normalize("Niños Héroes"));
            inserted["piloto"].AsBoolean.Should().BeFalse();
            inserted["version"].AsInt32.Should().Be(1);
            inserted["centro"]["coordinates"].AsBsonArray.Select(x => x.ToDouble()).Should().Equal(-99.11, 19.41);
            inserted.Contains("geom").Should().BeFalse();
        }
        finally
        {
            await client.DropDatabaseAsync(database);
        }
    }
}
