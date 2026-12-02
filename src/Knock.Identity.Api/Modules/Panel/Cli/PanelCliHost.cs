using Knock.Hosting.Security;
using Knock.Identity.Api.Common.Errors;
using Knock.Identity.Api.Hosting;
using Knock.Identity.Api.Hosting.Procesos;
using Knock.Identity.Api.Modules.Sesiones;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Knock.Identity.Api.Modules.Panel.Cli;

/// <summary>
/// Modo de herramienta del ensamblado de Identity (spec 033, R-25): <c>Knock.Identity.Api panel &lt;comando&gt;</c> arma solo los servicios que necesita
/// (MongoDB, Redis, llaves) con la misma configuración del entorno, ejecuta el comando y termina con código 0 o distinto de 0. Nunca levanta Kestrel,
/// ni controllers, ni el pipeline HTTP. No registra el comando ni sus argumentos en ningún registro ni en la telemetría: no agrega proveedores de registro.
/// </summary>
internal static class PanelCliHost
{
    public const string Verb = "panel";

    public static bool IsToolMode(IReadOnlyList<string> args) => args.Count > 0 && string.Equals(args[0], Verb, StringComparison.Ordinal);

    public static Task<int> RunAsync(string[] commandArgs)
    {
        var environmentName = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environments.Production;
        return RunAsync(commandArgs, environmentName, new SystemPanelCliConsole());
    }

    /// <summary>Registra solo lo que la herramienta necesita. No llama a <c>AddProcesosDeFondo</c>: registraría servicios hospedados y la vigilancia de procesos, que la herramienta no ejecuta.</summary>
    internal static void ConfigureServices(IServiceCollection services)
    {
        services.AddKnockData();
        services.AddSesionesModule();
        services.AddPanelModule();
        // Sesiones emite tokens con el JWT del servidor y escribe en la bandeja de salida (spec 054): sin estos dos registros el contenedor no valida.
        services.AddSingleton(provider => JwtSettingsFactory.Create(
            provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IHostEnvironment>()));
        services.AddOutboxStore();
    }

    internal static async Task<int> RunAsync(string[] commandArgs, string environmentName, IPanelCliConsole console, Action<IServiceCollection>? configureExtra = null)
    {
        ArgumentNullException.ThrowIfNull(commandArgs);
        ArgumentNullException.ThrowIfNull(console);
        try
        {
            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                ContentRootPath = AppContext.BaseDirectory,
                EnvironmentName = environmentName,
            });
            builder.Logging.ClearProviders();
            ConfigureServices(builder.Services);
            builder.Services.TryAddSingleton(console);
            builder.Services.AddSingleton<PanelCli>();
            configureExtra?.Invoke(builder.Services);

            // Build también valida los descriptores (Development): cualquier fallo de dependencias debe caer en el mensaje seguro.
            using var host = builder.Build();
            return await host.Services.GetRequiredService<PanelCli>().RunAsync(commandArgs, CancellationToken.None);
        }
        catch (DomainException exception) when (exception.Code is not null)
        {
            await console.Error.WriteLineAsync($"Error: la auditoría no se pudo escribir ({exception.Code}). Revise si el cambio se aplicó antes de repetirlo.");
            return PanelCli.ExitFailure;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // El mensaje de una excepción de dependencias puede traer la cadena de conexión: solo se dice el tipo de problema.
            await console.Error.WriteLineAsync("Error: no se pudo completar el comando (configuración o dependencias no disponibles). No se imprime el detalle para no exponer secretos.");
            return PanelCli.ExitFailure;
        }
    }
}
