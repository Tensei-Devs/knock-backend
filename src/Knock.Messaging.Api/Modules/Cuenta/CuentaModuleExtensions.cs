using Knock.Messaging.Api.Modules.Cuenta.Services;

namespace Knock.Messaging.Api.Modules.Cuenta;

/// <summary>Registro del módulo Cuenta de Mensajería (spec 039, ELI-02): borra y verifica lo de una persona eliminada. Solo esta clase es pública; el resto del módulo es internal.</summary>
public static class CuentaModuleExtensions
{
    public static IServiceCollection AddCuentaModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<CuentaEliminadaService>();
        return services;
    }
}
