using AwesomeAssertions;
using Knock.Contracts.Moderation;
using Knock.IntegrationTest.Support;
using Knock.Market.Api.Modules.Moderation.Data;
using MongoDB.Bson;
using MongoDB.Driver;
using StackExchange.Redis;
using Xunit;

namespace Knock.DatabaseTest;

/// <summary>Spec 031: registro del uso en la base y caché de decisiones en Redis (corre solo en CI con Docker).</summary>
public sealed class ModerationStoresTests
{
    private static readonly DateTime _now = new(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Save_StoresTheUsageWithoutContent_AndTheReasonCodeOnlyWhenPresent()
    {
        var fixture = await DocumentDbFixture.SharedAsync();
        using var client = new MongoClient(fixture.ConnectionString);
        var name = "moderacion_" + Guid.NewGuid().ToString("N");
        var database = client.GetDatabase(name);
        var store = new UsoModeracionStore(database);
        try
        {
            await store.SaveAsync(new ModerationUsage("texto", ModerationContext.MensajeChat, "texto", ModerationDecision.Rejected, ModerationSource.LocalList, ["odio"], "R1", 12, _now), CancellationToken.None);
            await store.SaveAsync(new ModerationUsage("imagen", ModerationContext.CotizacionNota, "texto", ModerationDecision.Approved, null, [], null, 3, _now), CancellationToken.None);

            var documents = await database.GetCollection<BsonDocument>("uso_moderacion").Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();

            var rejected = documents.Single(d => d["servicio"] == "texto");
            rejected["contexto"].AsString.Should().Be("mensaje_chat");
            rejected["decision"].AsString.Should().Be("rejected");
            rejected["origen"].AsString.Should().Be("lista_local");
            rejected["reasonCode"].AsString.Should().Be("R1");
            var approved = documents.Single(d => d["servicio"] == "imagen");
            approved["origen"].AsString.Should().Be("ninguno");
            approved.Contains("reasonCode").Should().BeFalse();
        }
        finally
        {
            await client.DropDatabaseAsync(name);
        }
    }

    [Fact]
    public async Task Cache_RoundTripsDecisions_IgnoresUnavailableAndDamagedValues_AndAlertsOncePerDay()
    {
        var fixture = await RedisFixture.SharedAsync();
        await using var redis = await ConnectionMultiplexer.ConnectAsync(fixture.ConnectionString);
        var store = new ConsumoModeracionStore(redis);
        var key = Guid.NewGuid().ToString("N");
        var lifetime = TimeSpan.FromMinutes(5);

        (await store.GetCachedAsync("texto", key, CancellationToken.None)).Lookup.Should().Be(CacheLookup.Miss);
        await store.SetCachedAsync("texto", key, new CachedDecision("v1", ModerationDecision.Unavailable, []), lifetime, CancellationToken.None);
        (await store.GetCachedAsync("texto", key, CancellationToken.None)).Lookup.Should().Be(CacheLookup.Miss);
        await store.SetCachedAsync("texto", key, new CachedDecision("v1", ModerationDecision.Rejected, ["odio", "violencia"]), lifetime, CancellationToken.None);

        var (lookup, decision) = await store.GetCachedAsync("texto", key, CancellationToken.None);

        lookup.Should().Be(CacheLookup.Hit);
        decision!.ThresholdVersion.Should().Be("v1");
        decision.Categories.Should().Equal("odio", "violencia");
        await redis.GetDatabase().StringSetAsync($"mod:texto:{key}", "dañado");
        (await store.GetCachedAsync("texto", key, CancellationToken.None)).Lookup.Should().Be(CacheLookup.Miss);
        var day = new DateOnly(2026, 11, 21);
        (await store.TryMarkAlertAsync(key, day, CancellationToken.None)).Should().BeTrue();
        (await store.TryMarkAlertAsync(key, day, CancellationToken.None)).Should().BeFalse();
    }
}
