using System.Security.Cryptography;
using AwesomeAssertions;
using Knock.DatabaseTest.Support;
using Knock.IntegrationTest.Support;
using MongoDB.Driver;
using Xunit;

namespace Knock.DatabaseTest.Scripts;

/// <summary>
/// Enmiendas del 2026-11-29 (specs 025 y 043): <c>db/025-z-verificaciones-retencion.js</c> y <c>db/043-z-reportes-retencion.js</c> crean los índices TTL de la retención de verificaciones
/// (365 días tras eliminar la cuenta) y de reportes decididos (730 días), de forma idempotente. Corre solo en el CI (necesita contenedores).
/// </summary>
public sealed class Spec025RetencionScriptTests
{
    [Fact]
    public async Task Scripts_Create_The_Retention_Indexes_Idempotently_CA_025_E01()
    {
        var documentDb = await DocumentDbFixture.SharedAsync();
        var name = "s025_ret_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6));
        using var client = new MongoClient(documentDb.ConnectionString);
        try
        {
            await using var tools = await MongoToolsContainer.StartAsync(documentDb, new Dictionary<string, string> { ["KNOCK_DB_IDENTITY"] = name });
            for (var run = 0; run < 2; run++)
            {
                foreach (var script in new[] { "025-z-verificaciones-retencion.js", "043-z-reportes-retencion.js" })
                {
                    var result = await tools.RunAsync("mongosh", "--nodb", "--quiet", "--file", $"{MongoToolsContainer.DbDirectory}/{script}");
                    result.ExitCode.Should().Be(0, result.Output);
                }
            }

            var database = client.GetDatabase(name);
            (await MongoIndexes.DescribeAsync(database, "verificaciones")).Should().Contain("conservarHasta_1_ttl conservarHasta:1 - ttl:0");
            (await MongoIndexes.DescribeAsync(database, "consentimientos")).Should().Contain("conservarHasta_1_ttl conservarHasta:1 - ttl:0");
            (await MongoIndexes.DescribeAsync(database, "reportes")).Should().Contain("decision_decididoEn_1_ttl decision.decididoEn:1 - ttl:63072000");
        }
        finally
        {
            await client.DropDatabaseAsync(name);
        }
    }
}
