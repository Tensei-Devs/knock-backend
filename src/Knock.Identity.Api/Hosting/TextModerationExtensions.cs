using Azure.Core;
using Azure.Identity;
using Knock.Contracts.Moderation;
using Knock.Identity.Api.Modules.TextModeration.Data;
using Knock.Identity.Api.Modules.TextModeration.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using StackExchange.Redis;

namespace Knock.Identity.Api.Hosting;

/// <summary>
/// Moderación de la spec 031 en Identidad, con el código fuente compartido con Mercado. La lista local se registra siempre (nombre de la cuenta: no sale del servicio);
/// el moderador de textos libres (reportes) solo con <c>Moderacion:Habilitado</c> o <c>solo_local</c>. Apagado rige el de respaldo, que falla cerrado.
/// </summary>
internal static class TextModerationExtensions
{
    private const string _database = "Identity";

    public static IServiceCollection AddIdentityTextModeration(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.TryAddSingleton(_ => ListaLocal.LoadEmbedded());
        services.AddOptions<ModerationOptions>().BindConfiguration(ModerationOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<ModerationOptions>, ModerationOptionsValidator>();
        var options = configuration.GetSection(ModerationOptions.SectionName).Get<ModerationOptions>() ?? new ModerationOptions();
        if (!options.Habilitado && options.Modo != ModerationModes.LocalOnly)
        {
            return services;
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddSingleton<IContentModerator, ModeradorDeTextoDeIdentidad>();
        if (options.Modo == ModerationModes.LocalOnly)
        {
            services.AddSingleton<IContentModeration>(provider => LocalOnlyModeration.Create(provider));
            return services;
        }

        services.TryAddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
        services
            .AddHttpClient<IContentSafetyClient, ContentSafetyClient>(http =>
            {
                http.BaseAddress = new Uri(options.ContentSafety.Endpoint!, UriKind.Absolute);
                http.Timeout = Timeout.InfiniteTimeSpan;
            })
            .RemoveAllLoggers();
        services.AddSingleton<IConsumoModeracionStore>(provider => new ConsumoModeracionStore(provider.GetRequiredService<IConnectionMultiplexer>()));
        services.AddSingleton<IUsoModeracionStore>(provider => new UsoModeracionStore(provider.GetRequiredKeyedService<IMongoDatabase>(_database)));
        services.AddSingleton<IContentModeration, ContentSafetyModerator>();
        return services;
    }
}

/// <summary>Adapta la spec 031 al <see cref="IContentModerator"/> de los reportes. La persona sale del <c>sub</c> del token; sin sesión se falla cerrado. Identidad no modera imágenes.</summary>
internal sealed class ModeradorDeTextoDeIdentidad(IContentModeration moderation, IHttpContextAccessor accessor) : IContentModerator
{
    private static readonly ModerationResult _unavailable = new(ModerationOutcome.Unavailable);

    public async Task<ModerationResult> ReviewTextAsync(string text, CancellationToken cancellationToken)
    {
        if (accessor.HttpContext?.User.FindFirst("sub")?.Value is not { Length: > 0 } user)
        {
            return _unavailable;
        }

        var verdict = await moderation.ModerateTextAsync(new TextModerationRequest(text, ModerationContext.SolicitudDescripcion, user), cancellationToken);
        return verdict.Decision switch
        {
            ModerationDecision.Approved => new ModerationResult(ModerationOutcome.Allowed),
            ModerationDecision.Rejected => new ModerationResult(ModerationOutcome.Rejected),
            _ => _unavailable,
        };
    }

    public Task<ModerationResult> ReviewImageAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken) => Task.FromResult(_unavailable);
}
