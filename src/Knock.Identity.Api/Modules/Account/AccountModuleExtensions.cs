using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Knock.Identity.Api.Hosting.Procesos.Outbox;
using Knock.Identity.Api.Hosting.Procesos.TareasProgramadas;
using Knock.Identity.Api.Modules.Account.Data;
using Knock.Identity.Api.Modules.Account.Domain;
using Knock.Identity.Api.Modules.Account.Services;
using Knock.Identity.Api.Modules.HomeAndCar.Services;
using Knock.Identity.Api.Modules.Moderation.Services;
using Knock.Identity.Api.Modules.Sesiones.Services;
using Knock.Identity.Api.Modules.Usuarios.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Knock.Identity.Api.Modules.Account;

/// <summary>Registro del módulo Account (spec 039: cuenta y datos personales). Solo esta clase es pública; el resto del módulo es internal.</summary>
public static class AccountModuleExtensions
{
    public static IServiceCollection AddAccountModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<AccountStore>();
        services.AddSingleton<ISessionCanceller, RedisSessionCanceller>();
        services.AddSingleton<ProfileCacheInvalidator>();
        services.AddSingleton<IAccountStore>(provider => provider.GetRequiredService<AccountStore>());
        services.AddSingleton<IAccountExportSource>(provider => provider.GetRequiredService<AccountStore>());
        services.AddSingleton<IAccountOutbox, AccountOutbox>();
        services.AddSingleton<PhoneChangeService>();
        services.AddSingleton<IRecoveryAttemptLimiter, RecoveryAttemptLimiter>();
        services.AddSingleton<AccessRecoveryService>();
        services.AddSingleton<RecoveryRejectionService>();
        // Lo que sigue de aprobar una recuperacion en el panel (spec 053, D-07): aviso a los dispositivos y sesiones canceladas.
        services.Replace(ServiceDescriptor.Singleton<IRecoverySessionClosures, RecoverySessionClosures>());
        services.AddSingleton<DataExportService>();
        services.AddOptions<OptionalConsentOptions>().BindConfiguration(OptionalConsentOptions.SectionName);
        services.AddSingleton<ConsentService>();
        // Rutas internas de Mercado (spec 039, §8): comparten dirección y clave con el historial (Services:Market). Sin ellas fallan cerrado con 503.
        services.AddOptions<MarketHistoryOptions>().BindConfiguration(MarketHistoryOptions.SectionName).ValidateDataAnnotations();
        services.AddHttpClient<MarketAccountClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<MarketHistoryOptions>>().Value;
            if (Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseAddress) && baseAddress.Scheme is "http" or "https")
            {
                client.BaseAddress = baseAddress;
            }

            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });
        services.TryAddSingleton<IMarketAccountClient>(provider => provider.GetRequiredService<MarketAccountClient>());
        services.TryAddSingleton<IMarketExport>(provider => provider.GetRequiredService<MarketAccountClient>());
        // Mensajería (spec 039, R-22; spec 054, T-09): comparte dirección y clave con la entrega de avisos (Services:Messaging). Sin ellas la tarea se reintenta.
        services.AddOptions<EntregaInternaOptions>().BindConfiguration(EntregaInternaOptions.SectionName);
        services.AddHttpClient<MessagingExportClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<EntregaInternaOptions>>().Value;
            if (Uri.TryCreate(options.Messaging.BaseUrl, UriKind.Absolute, out var baseAddress) && baseAddress.Scheme is "http" or "https")
            {
                client.BaseAddress = baseAddress;
            }

            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });
        services.TryAddSingleton<IMessagingExport>(provider => provider.GetRequiredService<MessagingExportClient>());
        services.TryAddSingleton<IMessagingDeletion>(provider => provider.GetRequiredService<MessagingExportClient>());
        services.AddExportStorage();
        services.AddSingleton<IExportNotice, OutboxExportNotice>();
        services.AddSingleton<LatestExportService>();
        services.AddSingleton<IManejadorDeTarea, PrepararExportacionHandler>();
        services.AddSingleton<PendingService>();
        services.AddSingleton<IEliminacionesStore>(provider => new EliminacionesStore(provider.GetRequiredKeyedService<MongoDB.Driver.IMongoDatabase>(Hosting.DataExtensions.DatabaseKey)));
        // Firebase Authentication (spec 039, FIR-04): con `Firebase:ServiceAccount` borra usuarios por UID; sin ella la eliminación completa responde 503 `firebase_unavailable` antes de borrar nada.
        services.TryAddSingleton<IFirebaseUsers>(provider => string.IsNullOrWhiteSpace(provider.GetRequiredService<IConfiguration>()["Firebase:ServiceAccount"])
            ? new UnconfiguredFirebaseUsers()
            : new FirebaseUsers(provider.GetRequiredService<IConfiguration>()));
        services.TryAddSingleton<IFirebaseAccountEraser, FirebaseAccountEraser>();
        services.TryAddSingleton<IFirebaseUidRegistry, FirebaseUidRegistry>();
        services.AddSingleton<AccountErasureService>();
        services.AddSingleton<AccountDeletionService>();
        services.AddSingleton<IManejadorDeTarea, EliminarCuentaHandler>();
        services.AddSingleton<IManejadorDeTarea, VerificarEliminacionesHandler>();
        services.AddSingleton<IManejadorDeTarea, VencerRecuperacionHandler>();
        return services;
    }

    /// <summary>
    /// Con <c>Exportaciones:Blob:Habilitado=false</c> (por omisión) queda <see cref="UnavailableExportStorage"/> (falla cerrado) sin tocar Azure; encendido, usa el contenedor privado <c>exportaciones</c>
    /// con la identidad administrada (el <see cref="TokenCredential"/> registrado o <see cref="DefaultAzureCredential"/>). Un doble registrado antes gana.
    /// </summary>
    internal static IServiceCollection AddExportStorage(this IServiceCollection services)
    {
        services.AddOptions<ExportBlobOptions>().BindConfiguration(ExportBlobOptions.SectionName).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<ExportBlobOptions>, ExportBlobOptionsValidator>());
        services.TryAddSingleton<IExportStorage>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<ExportBlobOptions>>().Value;
            return options.Habilitado
                ? new AzureExportStorage(
                    new BlobServiceClient(new Uri(options.CuentaUrl), provider.GetService<TokenCredential>() ?? new DefaultAzureCredential()),
                    provider.GetRequiredService<TimeProvider>())
                : new UnavailableExportStorage();
        });
        return services;
    }
}
