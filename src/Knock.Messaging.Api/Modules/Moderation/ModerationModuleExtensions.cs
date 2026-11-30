using Azure.Core;
using Azure.Identity;
using Knock.Contracts.Moderation;
using Knock.Messaging.Api.Modules.Moderation.Data;
using Knock.Messaging.Api.Modules.Moderation.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Knock.Messaging.Api.Modules.Moderation;

/// <summary>Moderación de la spec 031 en Mensajería (R-02), con el código fuente compartido con Mercado. Solo esta clase es pública.</summary>
public static class ModerationModuleExtensions
{
    /// <summary>
    /// Con <c>Moderacion:Habilitado</c> (Content Safety) o <c>Moderacion:Modo=solo_local</c> (solo Development) registra el moderador de la spec 031, que gana al modo sin revisión.
    /// Apagado no registra ninguno y rige el de Conversaciones: «no disponible», salvo <c>Moderacion:PermitirSinModeracion</c> en Development. Va ANTES de <c>AddConversacionesModule</c>.
    /// Necesita el cliente de Redis y la base de MongoDB que ya registra el servicio.
    /// </summary>
    public static IServiceCollection AddModerationModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddOptions<ModerationOptions>().BindConfiguration(ModerationOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<ModerationOptions>, ModerationOptionsValidator>();
        var options = configuration.GetSection(ModerationOptions.SectionName).Get<ModerationOptions>() ?? new ModerationOptions();
        if (!options.Habilitado && options.Modo != ModerationModes.LocalOnly)
        {
            return services;
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.TryAddSingleton(_ => ListaLocal.LoadEmbedded());
        services.AddSingleton<IContentModerator, ModeradorDeChat>();
        if (options.Modo == ModerationModes.LocalOnly)
        {
            services.AddSingleton<IContentModeration>(provider => LocalOnlyModeration.Create(provider));
        }
        else
        {
            AddAzure(services, options);
        }

        return services;
    }

    private static void AddAzure(IServiceCollection services, ModerationOptions options)
    {
        // Sin llave (la cuenta tiene `local_auth_enabled=false`): el token sale de la identidad administrada del servicio; un TokenCredential ya registrado gana.
        services.TryAddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
        services
            .AddHttpClient<IContentSafetyClient, ContentSafetyClient>(http =>
            {
                // Con un punto de conexión inválido el validador impide arrancar antes de que alguien pida este cliente.
                http.BaseAddress = new Uri(options.ContentSafety.Endpoint!, UriKind.Absolute);
                http.Timeout = Timeout.InfiniteTimeSpan;
            })
            .RemoveAllLoggers();
        services.AddModerationData();
        services.AddSingleton<IContentModeration, ContentSafetyModerator>();
    }
}
