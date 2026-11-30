extern alias MarketApi;

using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Modules.Assistant.Data;
using MarketApi::Knock.Market.Api.Modules.Assistant.Services.Vision;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Xunit;

namespace Knock.IntegrationTest.Assistant;

/// <summary>Spec 067 (R-09, CA-08): la reserva atómica sobre Redis real no deja pasar más llamadas que las que caben, aunque lleguen juntas.</summary>
public sealed class Spec067TopesRedisTests
{
    [Theory]
    [InlineData(3, 100, 100)]
    [InlineData(100, 3, 100)]
    [InlineData(100, 100, 3)]
    public async Task Reservas_Simultaneas_Respetan_Cada_Tope_CA_067_08(int perMonth, int perMinute, int perPerson)
    {
        var redis = await RedisTestFixture.SharedAsync();
        await using var multiplexer = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        var options = Options.Create(new SugerenciaOficioOptions { Limites = new() { LlamadasPorMes = perMonth, LlamadasPorMinuto = perMinute, LlamadasPorPersonaPorDia = perPerson } });
        // Reloj fijo y propio de cada caso: las claves del mes y del minuto no se comparten entre casos ni con otra corrida.
        var clock = new FixedClock(new DateTimeOffset(2100 + perMonth + (2 * perMinute), 1, 1, 12, 0, 0, TimeSpan.Zero));
        var quota = new ConsumoSugerenciaRedis(multiplexer, options, clock);
        var sub = Guid.NewGuid().ToString("D");
        var keys = ConsumoSugerenciaRedis.Claves(sub, clock.GetUtcNow());
        await multiplexer.GetDatabase().KeyDeleteAsync(keys);

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => quota.ReservarAsync(sub, CancellationToken.None)));

        results.Count(r => r == ReservaDeSugerencia.Reservada).Should().Be(3);
        results.Count(r => r == ReservaDeSugerencia.TopeAgotado).Should().Be(17);
        foreach (var key in keys)
        {
            ((long)await multiplexer.GetDatabase().StringGetAsync(key)).Should().Be(3);
            (await multiplexer.GetDatabase().KeyTimeToLiveAsync(key)).Should().NotBeNull();
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
