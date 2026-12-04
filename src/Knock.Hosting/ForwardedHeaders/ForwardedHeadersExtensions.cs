using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ForwardedHeaderFlags = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders;

namespace Knock.Hosting.ForwardedHeaders;

public static class ForwardedHeadersExtensions
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>
    /// IP real y esquema detrás del proxy: solo se aceptan <c>X-Forwarded-For</c> y <c>X-Forwarded-Proto</c> de los proxies y redes de <c>ForwardedHeaders:KnownProxies</c> y
    /// <c>ForwardedHeaders:KnownNetworks</c> (CIDR). Sin ninguno configurado NO se confía en nadie (ni siquiera en loopback): se usa la IP de la conexión.
    /// El repositorio no trae valores de producción; una persona los define al desplegar.
    /// </summary>
    public static IServiceCollection AddKnockForwardedHeaders(this IServiceCollection services)
    {
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration, IHostEnvironment>((options, configuration, environment) =>
        {
            options.ForwardLimit = ForwardLimitOf(configuration);
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();

            foreach (var proxy in configuration.GetSection($"{SectionName}:KnownProxies").Get<string[]>() ?? [])
            {
                options.KnownProxies.Add(IPAddress.TryParse(proxy, out var address)
                    ? address
                    : throw new InvalidOperationException($"{SectionName}:KnownProxies has an entry that is not an IP address."));
            }

            foreach (var network in configuration.GetSection($"{SectionName}:KnownNetworks").Get<string[]>() ?? [])
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.TryParse(network, out var parsed)
                    ? parsed
                    : throw new InvalidOperationException($"{SectionName}:KnownNetworks has an entry that is not a CIDR network."));
            }

            ForwardedHeadersValidator.Validate(options, environment);

            // El middleware confía en TODOS los remitentes cuando no hay proxies ni redes: sin configuración se deshabilita el reenvío.
            // Con proxies de confianza también se lee X-Forwarded-Proto (sin él `IsHttps` sería siempre falso detrás del ingress y HSTS no
            // saldría nunca); X-Forwarded-Host no se procesa.
            options.ForwardedHeaders = options.KnownProxies.Count > 0 || options.KnownIPNetworks.Count > 0
                ? ForwardedHeaderFlags.XForwardedFor | ForwardedHeaderFlags.XForwardedProto
                : ForwardedHeaderFlags.None;
        });
        return services;
    }

    /// <summary>Spec 035, R-12: 1 en la puerta de entrada. Un servicio detrás del ingreso interno recibe además el salto de la puerta de entrada y usa 2.</summary>
    private static int ForwardLimitOf(IConfiguration configuration)
    {
        var limit = configuration.GetValue<int?>($"{SectionName}:ForwardLimit") ?? 1;
        return limit is 1 or 2 ? limit : throw new InvalidOperationException($"{SectionName}:ForwardLimit must be 1 or 2.");
    }
}
