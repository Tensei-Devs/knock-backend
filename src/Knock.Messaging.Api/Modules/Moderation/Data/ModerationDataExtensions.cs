using MongoDB.Driver;
using StackExchange.Redis;

namespace Knock.Messaging.Api.Modules.Moderation.Data;

/// <summary>Almacenes de la moderación: cuota y caché en Redis y registro de uso en la base <c>messaging</c> (spec 031, R-10, R-11 y R-17).</summary>
internal static class ModerationDataExtensions
{
    /// <summary>Base de <c>Mongo:Databases</c> donde Mensajería guarda <c>uso_moderacion</c>.</summary>
    private const string _database = "Messaging";

    public static IServiceCollection AddModerationData(this IServiceCollection services)
    {
        services.AddSingleton<IConsumoModeracionStore>(provider => new ConsumoModeracionStore(provider.GetRequiredService<IConnectionMultiplexer>()));
        services.AddSingleton<IUsoModeracionStore>(provider => new UsoModeracionStore(provider.GetRequiredKeyedService<IMongoDatabase>(_database)));
        return services;
    }
}
