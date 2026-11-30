extern alias MarketApi;

using AwesomeAssertions;
using MarketApi::Knock.Market.Api.Modules.Requests;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using Xunit;

namespace Knock.IntegrationTest.Requests;

/// <summary>Spec 052, R-20 y CA-33: el rango del asistente coincide con la referencia de mercado de la spec 048 sobre la base real.</summary>
public sealed class Spec052RangoDeMercadoRealTests
{
    [Fact]
    public async Task AssistantRange_MatchesTheMarketReference_AndFallsBackToTheTrade_CA_052_33()
    {
        await using var host = await Spec020Host.StartAsync();
        await SeedAsync(host, "fijo", [100, 200, 300, 400, 500, 600, 700, 800, 900, 1000, 1100, 1200]);
        using var scope = host.Services.CreateScope();
        var api = scope.ServiceProvider.GetRequiredService<IRequestsApi>();

        (await api.GetPriceRangeAsync(Spec020Host.Plumbing, "fijo", CancellationToken.None)).Should().Be(("mercado", 375, 925, 12));
        (await api.GetPriceRangeAsync(Spec020Host.Plumbing, "visita", CancellationToken.None)).Should().Be(("categoria", 375, 925, 12));
        (await api.GetPriceRangeAsync(Spec020Host.Workshop, "fijo", CancellationToken.None)).Should().BeNull();
    }

    private static async Task SeedAsync(Spec020Host host, string type, int[] prices)
    {
        var requests = prices.Select(_ => new BsonDocument { ["_id"] = ObjectId.GenerateNewId(), ["oficioClave"] = Spec020Host.Plumbing, ["clienteId"] = Guid.NewGuid().ToString("D") }).ToList();
        await host.Database.GetCollection<BsonDocument>("solicitudes").InsertManyAsync(requests);
        var quotes = prices.Select((price, i) => new BsonDocument
        {
            ["_id"] = ObjectId.GenerateNewId(),
            ["solicitudId"] = requests[i]["_id"],
            ["tecnicoId"] = ObjectId.GenerateNewId(),
            ["estado"] = "aceptada",
            ["tipoPrecio"] = type,
            ["precio"] = price,
            ["aceptadaEn"] = DateTime.UtcNow.AddDays(-5),
            ["creadoEn"] = DateTime.UtcNow,
        });
        await host.Database.GetCollection<BsonDocument>("cotizaciones").InsertManyAsync(quotes);
    }
}
