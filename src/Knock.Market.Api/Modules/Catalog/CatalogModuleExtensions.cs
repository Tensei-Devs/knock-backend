using Knock.Contracts.Catalog;
using Knock.Contracts.Moderation;
using Knock.Hosting.Data;
using Knock.Hosting.Redis;
using Knock.Market.Api.Common.Accounts;
using Knock.Market.Api.Common.Moderation;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Catalog.Data;
using Knock.Market.Api.Modules.Catalog.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Modules.Catalog;

/// <summary>Registro del módulo Catalog. Solo esta clase y <see cref="ICatalogApi"/> son públicas; el resto del módulo es internal.</summary>
public static class CatalogModuleExtensions
{
    /// <summary>Nombre del módulo y clave de su base (<c>Mongo:Databases:Catalog</c>).</summary>
    public const string ModuleKey = "Catalog";

    public static IServiceCollection AddCatalogModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddKnockMongoDatabase(ModuleKey);
        services.AddOptions<CatalogCacheOptions>().BindConfiguration(CatalogCacheOptions.SectionName);
        services.AddSingleton<IValidateOptions<CatalogCacheOptions>, CatalogCacheOptionsValidator>();
        // Sin cadena de Redis la caché queda deshabilitada y las lecturas van a MongoDB (igual que cuando Redis falla);
        // sin esto, la exportación del OpenAPI y los entornos sin Redis no podrían arrancar la API (spec 003: Market arranca sin Redis).
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString(KnockRedisOptions.ConnectionStringName)))
        {
            services.AddSingleton<DisabledCatalogCache>();
            services.AddSingleton<ICatalogCache>(sp => sp.GetRequiredService<DisabledCatalogCache>());
            services.AddSingleton<ISearchResponseCache>(sp => sp.GetRequiredService<DisabledCatalogCache>());
        }
        else
        {
            services.AddKnockRedis(Knock.Market.Api.Hosting.MarketRedis.ClientName);
            services.AddSingleton<RedisCatalogCache>();
            services.AddSingleton<ICatalogCache>(sp => sp.GetRequiredService<RedisCatalogCache>());
            services.AddSingleton<ISearchResponseCache>(sp => sp.GetRequiredService<RedisCatalogCache>());
        }
        services.AddSingleton<CatalogStore>();
        services.AddSingleton<IAccountEraser, CatalogAccountEraser>();
        services.AddSingleton<IActiveOficios>(sp => sp.GetRequiredService<CatalogStore>());
        services.AddOptions<SearchCursorOptions>().BindConfiguration(SearchCursorOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IPostConfigureOptions<SearchCursorOptions>, DevelopmentSearchCursorKey>();
        services.AddSingleton<IValidateOptions<SearchCursorOptions>, SearchCursorOptionsValidator>();
        services.TryAddSingleton<IFiltroDatosPersonales, FiltroDatosPersonalesNoDisponible>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<BusquedaStore>();
        services.AddSingleton<IBusquedaSource, BusquedaSource>();
        services.AddScoped<BusquedaBloqueos>();
        services.AddSingleton<BusquedaService>(sp => new BusquedaService(
            sp.GetRequiredService<IBusquedaSource>(), sp.GetRequiredService<ISearchResponseCache>(),
            sp.GetRequiredService<IFiltroDatosPersonales>(), sp.GetRequiredService<TimeProvider>(),
            Convert.FromBase64String(sp.GetRequiredService<IOptions<SearchCursorOptions>>().Value.Key!)));
        services.AddSingleton<IWaitlistStore, WaitlistStore>();
        services.AddSingleton<WaitlistService>();
        services.AddSingleton<NeighborhoodLocator>();
        services.AddSingleton<INeighborhoodLocator>(sp => sp.GetRequiredService<NeighborhoodLocator>());
        services.AddSingleton<INeighborhoodNames, NeighborhoodNames>();
        services.AddScoped<ICatalogApi, CatalogApi>();
        services.AddScoped<INeighborhoodCenterCatalog, CatalogApi>();
        services.AddScoped<CatalogSeeder>();
        services.AddScoped<OficioQueries>();
        services.AddScoped<ZonaService>();
        services.AddSingleton<CatalogAdminStore>();
        services.AddSingleton<CatalogAdminService>();
        services.AddSingleton<ITradeAdminStore, TradeAdminStore>();
        services.AddSingleton<TradeAdminService>();
        services.AddSingleton<ITradeRequestStore, TradeRequestStore>();
        services.TryAddSingleton<IContentModerator, UnavailableTextModerator>();
        services.AddSingleton<TradeRequestService>();
        return services;
    }
}
