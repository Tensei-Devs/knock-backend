using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Knock.Market.Api.Modules.Assistant.Services;
using StackExchange.Redis;

namespace Knock.Market.Api.Modules.Assistant.Data;

internal enum VisionAdmission { Reserved, Limit, Unavailable }

internal interface IVisionQuota
{
    Task<VisionAdmission> ReserveAsync(string subject, CancellationToken cancellationToken);
}

internal sealed class VisionQuota(IServiceProvider services, VisionOptions options, TimeProvider clock) : IVisionQuota
{
    private const string _reserve = """
        for i = 1, 3 do
          if tonumber(redis.call('GET', KEYS[i]) or '0') >= tonumber(ARGV[i]) then return 0 end
        end
        for i = 1, 3 do
          if redis.call('INCR', KEYS[i]) == 1 then redis.call('EXPIRE', KEYS[i], ARGV[i + 3]) end
        end
        return 1
        """;

    public async Task<VisionAdmission> ReserveAsync(string subject, CancellationToken cancellationToken)
    {
        var limits = options.Limites;
        if (limits.LlamadasPorMes is < 1 or > 4000
            || limits.LlamadasPorMinuto is < 1 or > 15
            || limits.LlamadasPorPersonaPorDia is < 1 or > 5)
        {
            return VisionAdmission.Unavailable;
        }

        var now = clock.GetUtcNow();
        var person = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(subject)));
        RedisKey[] keys =
        [
            "vision:{quota}:month:" + now.ToString("yyyyMM", CultureInfo.InvariantCulture),
            "vision:{quota}:minute:" + (now.ToUnixTimeSeconds() / 60).ToString(CultureInfo.InvariantCulture),
            "vision:{quota}:day:" + now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ":" + person,
        ];
        try
        {
            if (services.GetService<IConnectionMultiplexer>() is not { } redis)
            {
                return VisionAdmission.Unavailable;
            }

            var status = (int)await redis.GetDatabase().ScriptEvaluateAsync(_reserve, keys,
                [limits.LlamadasPorMes, limits.LlamadasPorMinuto, limits.LlamadasPorPersonaPorDia, 2764800, 120, 172800])
                .WaitAsync(cancellationToken);
            return status == 1 ? VisionAdmission.Reserved : VisionAdmission.Limit;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or InvalidCastException)
        {
            return VisionAdmission.Unavailable;
        }
    }
}
