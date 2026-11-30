using System.Security.Cryptography;
using AwesomeAssertions;
using Knock.DatabaseTest.Support;
using Knock.IntegrationTest.Support;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.DatabaseTest.Scripts;

/// <summary>
/// Enmiendas del 2026-11-29 (specs 020, 024 y 032): <c>db/020-z-cuentas-eliminadas.js</c> programa un solo barrido, <c>db/024-z-uso-ia-retencion.js</c> pone el TTL de 180 días y
/// <c>db/032-subidas-imagen-url.js</c> crea el índice por dirección; los tres son idempotentes. Corre solo en el CI (necesita contenedores).
/// </summary>
public sealed class Spec020CuentasEliminadasScriptTests
{
    [Fact]
    public async Task Scripts_Create_The_Indexes_And_One_Sweep_Idempotently_CA_020_E10()
    {
        var documentDb = await DocumentDbFixture.SharedAsync();
        var name = "s020_deleted_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6));
        using var client = new MongoClient(documentDb.ConnectionString);
        try
        {
            await using var tools = await MongoToolsContainer.StartAsync(documentDb, new Dictionary<string, string> { ["KNOCK_DB_MARKET"] = name });
            for (var run = 0; run < 2; run++)
            {
                foreach (var script in new[] { "020-z-cuentas-eliminadas.js", "024-z-uso-ia-retencion.js", "032-subidas-imagen-url.js" })
                {
                    var result = await tools.RunAsync("mongosh", "--nodb", "--quiet", "--file", $"{MongoToolsContainer.DbDirectory}/{script}");
                    result.ExitCode.Should().Be(0, result.Output);
                }
            }

            var database = client.GetDatabase(name);
            (await database.GetCollection<BsonDocument>("tareas_programadas").CountDocumentsAsync(new BsonDocument("tipo", "BarrerCuentasEliminadas"))).Should().Be(1);
            (await MongoIndexes.DescribeAsync(database, "cuentas_eliminadas")).Should().Contain("borradaEn_1_intentadaEn_1 borradaEn:1,intentadaEn:1 - ttl:-");
            (await MongoIndexes.DescribeAsync(database, "uso_ia")).Should().Contain("creadoEn_1_ttl creadoEn:1 - ttl:15552000");
            (await MongoIndexes.DescribeAsync(database, "subidas_imagen")).Should().Contain("url_1 url:1 - ttl:-");
        }
        finally
        {
            await client.DropDatabaseAsync(name);
        }
    }
}
