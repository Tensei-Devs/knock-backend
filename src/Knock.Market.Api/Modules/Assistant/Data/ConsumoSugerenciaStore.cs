using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Knock.Market.Api.Modules.Assistant.Services.Vision;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Knock.Market.Api.Modules.Assistant.Data;

/// <summary>Resultado de reservar una llamada antes de hacerla (spec 067, R-09).</summary>
internal enum ReservaDeSugerencia { Reservada, TopeAgotado, NoDisponible }

internal interface IConsumoSugerencia
{
    Task<ReservaDeSugerencia> ReservarAsync(string sub, CancellationToken cancellationToken);
}

/// <summary>
/// Topes de R-09 en Redis, atómicos (un solo script): mensual global, por minuto global y por persona y día (UTC). La clave de la persona lleva una huella del <c>sub</c>, nunca el <c>sub</c> (CA-10).
/// Si Redis no responde no se llama a Azure.
/// </summary>
internal sealed class ConsumoSugerenciaRedis(IConnectionMultiplexer redis, IOptions<SugerenciaOficioOptions> options, TimeProvider clock) : IConsumoSugerencia
{
    private const string _reserveScript = """
        for i = 1, 3 do
          if tonumber(redis.call('GET', KEYS[i]) or '0') >= tonumber(ARGV[i]) then return 1 end
        end
        for i = 1, 3 do
          redis.call('INCR', KEYS[i])
          if redis.call('TTL', KEYS[i]) == -1 then redis.call('EXPIRE', KEYS[i], ARGV[i + 3]) end
        end
        return 0
        """;

    private static readonly int _monthSeconds = (int)TimeSpan.FromDays(40).TotalSeconds;
    private static readonly int _minuteSeconds = (int)TimeSpan.FromMinutes(2).TotalSeconds;
    private static readonly int _daySeconds = (int)TimeSpan.FromHours(48).TotalSeconds;

    public async Task<ReservaDeSugerencia> ReservarAsync(string sub, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(sub);
        cancellationToken.ThrowIfCancellationRequested();
        var limits = options.Value.Limites;
        try
        {
            var reply = await redis.GetDatabase().ScriptEvaluateAsync(
                _reserveScript,
                Claves(sub, clock.GetUtcNow()),
                [limits.LlamadasPorMes, limits.LlamadasPorMinuto, limits.LlamadasPorPersonaPorDia, _monthSeconds, _minuteSeconds, _daySeconds]);
            return (int)reply == 0 ? ReservaDeSugerencia.Reservada : ReservaDeSugerencia.TopeAgotado;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or InvalidCastException)
        {
            return ReservaDeSugerencia.NoDisponible;
        }
    }

    /// <summary>Claves del mes, del minuto y de la persona en el día, en el orden de los topes.</summary>
    internal static RedisKey[] Claves(string sub, DateTimeOffset now)
    {
        var utc = now.UtcDateTime;
        var person = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("sugerencia-oficio:" + sub)))[..32];
        return
        [
            "sugerencia:mes:" + utc.ToString("yyyyMM", CultureInfo.InvariantCulture),
            "sugerencia:minuto:" + utc.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture),
            "sugerencia:persona:" + person + ":" + utc.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
        ];
    }
}
