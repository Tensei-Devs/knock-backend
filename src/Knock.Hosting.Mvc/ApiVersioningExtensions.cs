using Asp.Versioning;

namespace Knock.Hosting.Mvc;

public static class ApiVersioningExtensions
{
    /// <summary>Versión en la ruta (<c>/api/v1/...</c>), sin versión por omisión: una ruta sin versión no existe.</summary>
    public static IServiceCollection AddKnockApiVersioning(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services
            .AddApiVersioning(options =>
            {
                // La versión por omisión es 1.0 y no se asume cuando falta: son los valores por omisión de la biblioteca.
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc();
        return services;
    }
}
