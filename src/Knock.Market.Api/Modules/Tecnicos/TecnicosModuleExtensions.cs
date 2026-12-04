using Knock.Contracts.Moderation;
using Knock.Hosting.Data;
using Knock.Market.Api.Common.Accounts;
using Knock.Market.Api.Common.Crypto;
using Knock.Market.Api.Common.Moderation;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Tecnicos.Data;
using Knock.Market.Api.Modules.Tecnicos.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Knock.Market.Api.Modules.Tecnicos;

/// <summary>Registro del módulo Tecnicos (spec 046). Solo esta clase es pública; el resto del módulo es internal.</summary>
public static class TecnicosModuleExtensions
{
    /// <summary>Nombre del módulo y clave de su base (<c>Mongo:Databases:Tecnicos</c>).</summary>
    public const string ModuleKey = "Tecnicos";

    public static IServiceCollection AddTecnicosModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddKnockMongoDatabase(ModuleKey);
        services.AddOptions<FieldEncryptionOptions>().BindConfiguration(FieldEncryptionOptions.SectionName);
        services.TryAddSingleton<FieldCipher>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ITechnicianProfileStore, TechnicianProfileStore>();
        services.AddScoped<ITecnicosApi, TecnicosApi>();
        services.TryAddSingleton<IContentModerator, UnavailableTextModerator>();
        services.AddScoped<TechnicianRegistrationService>();
        services.AddMemoryCache();
        services.AddScoped<ITechnicianProfileReader, TechnicianProfileStore>();
        services.AddScoped<TechnicianProfileService>();
        services.AddOptions<TecnicosOptions>().BindConfiguration(TecnicosOptions.SectionName);
        services.AddScoped<ITechnicianSelfStore, TechnicianSelfStore>();
        services.AddScoped<MyTechnicianService>();
        services.AddScoped<ITechnicianLookupReader, TechnicianLookupStore>();
        services.AddScoped<ITechnicianOwnerReader, TechnicianLookupStore>();
        services.AddScoped<TechnicianBlockFilter>();
        services.AddSingleton<TechnicianReadCache>();
        services.AddScoped<ITechnicianMapReader, TechnicianMapStore>();
        services.AddScoped<TechnicianMapService>();
        services.AddScoped<ITechnicianExploreReader, TechnicianExploreStore>();
        services.AddScoped<TechnicianExploreService>();
        services.AddScoped<TechnicianLookupService>();
        services.AddScoped<TrabajoStore>();
        services.AddScoped<TecnicoTrabajoService>();
        services.AddScoped<IServiceStore, ServiceStore>();
        services.AddScoped<IReputationReader, TechnicianReputationStore>();
        services.AddScoped<TechnicianReputationService>();
        services.AddScoped<IWorkPhotoReader, WorkPhotoStore>();
        services.AddScoped<WorkPhotoStore>();
        services.AddScoped<WorkPhotoPublicationService>();
        services.AddScoped<TechnicianWorkPhotoService>();
        services.AddScoped<ServiceService>();
        services.AddScoped<TechnicianAccountStore>();
        services.AddScoped<IAccountEraser, TecnicosAccountEraser>();
        services.AddScoped<ITecnicosApi, TecnicosApi>();
        services.AddScoped<ITechnicianModerationStore, TechnicianModerationStore>();
        services.AddScoped<TechnicianHideService>();
        return services;
    }
}
