using Microsoft.Extensions.DependencyInjection.Extensions;
using Yarp.ReverseProxy.Transforms;

namespace Knock.Gateway.Hosting.AppCheck;

/// <summary>Spec 065: App Check en observación. Con <c>AppCheck:Modo=off</c> no se registra ningún componente.</summary>
internal static class AppCheckExtensions
{
    /// <summary>Encabezado compartido con la app (§7.1, frontend 050).</summary>
    public const string HeaderName = "X-Firebase-AppCheck";

    /// <summary>R-09: el encabezado nunca se reenvía a un servicio interno, en ningún modo.</summary>
    public static IReverseProxyBuilder AddKnockAppCheckHeaderRemoval(this IReverseProxyBuilder builder) =>
        builder.AddTransforms(context => context.AddRequestHeaderRemove(HeaderName));

    public static IServiceCollection AddKnockGatewayAppCheck(this IServiceCollection services, IConfiguration configuration)
    {
        if (AppCheckSettings.Read(configuration) is not { } settings)
        {
            return services;
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient(AppCheckKeys.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize = 64 * 1024;
        }).RemoveAllLoggers();
        services.AddSingleton(settings);
        services.AddSingleton<AppCheckKeys>();
        services.AddSingleton<AppCheckVerifier>();
        services.AddSingleton<AppCheckRecorder>();
        services.AddHostedService(provider => provider.GetRequiredService<AppCheckKeys>());
        services.AddHostedService(provider => provider.GetRequiredService<AppCheckRecorder>());
        return services;
    }

    public static IApplicationBuilder UseKnockAppCheck(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.ApplicationServices.GetService<AppCheckSettings>() is null ? app : app.UseMiddleware<AppCheckMiddleware>();
    }
}
