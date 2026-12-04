using Knock.Hosting.Procesos;
using Knock.Market.Api.Common.Bandeja;
using Knock.Market.Api.Common.TareasProgramadas;
using Knock.Market.Api.Modules.Assistant;
using Knock.Market.Api.Modules.Catalog;
using Knock.Market.Api.Modules.Media;
using Knock.Market.Api.Modules.Moderation;
using Knock.Market.Api.Modules.Requests;
using Knock.Market.Api.Modules.Reviews;
using Knock.Market.Api.Modules.Tecnicos;
using Knock.Market.Api.Modules.Trust;

namespace Knock.Market.Api.Hosting;

internal static class ModulesExtensions
{
    public static IServiceCollection AddKnockModules(this IServiceCollection services, IConfiguration configuration, bool isDevelopment)
    {
        services.AddModerationModule(configuration);
        services.AddAssistantModule(configuration).AddCatalogModule(configuration).AddMediaModule(isDevelopment).AddRequestsModule().AddTrustModule().AddTecnicosModule().AddReviewsModule();
        services.AddOptions<TareasProgramadasOptions>().BindConfiguration("TareasProgramadas")
            .Validate(x => x.IntervaloSegundos > 0, "TareasProgramadas:IntervaloSegundos must be positive.").ValidateOnStart();
        services.AddScoped<EjecutorDeTareasProgramadas>();
        services.AddHostedService<TareasProgramadasHostedService>();
        services.AddOptions<BandejaOptions>().BindConfiguration(BandejaOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
        services.AddHttpClient(EntregaReporteNoTerminado.ClientName).RemoveAllLoggers();
        services.AddScoped<IEntregaDeBandeja, EntregaReporteNoTerminado>();
        services.AddScoped<IEntregaDeBandeja, EntregaVisitaBloqueada>();
        services.AddHttpClient(EntregaOpinionModerada.IdentityClientName).RemoveAllLoggers();
        services.AddHttpClient(EntregaOpinionModerada.MessagingClientName).RemoveAllLoggers();
        services.AddScoped<IEntregaDeBandeja, EntregaOpinionModerada>();
        services.AddScoped<IEntregaDeBandeja, EntregaOpinionConsultada>();
        services.AddScoped<IEntregaDeBandeja, EntregaTecnicoNoSePresento>();
        services.AddScoped<IEntregaDeBandeja, EntregaOpinionNueva>();
        services.AddScoped<IEntregaDeBandeja, EntregaCotizacionElegida>();
        services.AddScoped<IEntregaDeBandeja, EntregaVisitaAfectada>();
        services.AddHttpClient(EntregaTecnicoRegistrado.ClientName).RemoveAllLoggers();
        services.AddScoped<IEntregaDeBandeja, EntregaTecnicoRegistrado>();
        services.AddScoped<IEntregaDeBandeja, EntregaTecnicoEliminado>();
        services.AddScoped<IEntregaDeBandeja, EntregaAvisoNoDisponible>();
        services.AddHttpClient(EntregaCambioDeOficio.ClientName).RemoveAllLoggers();
        services.AddScoped<IEntregaDeBandeja, EntregaCambioDeOficio>();
        services.AddScoped<IEntregaDeBandeja, EntregaPermisoFotos>();
        foreach (var notice in AvisosDeSolicitud.All.Concat(AvisosDeVisita.All).Concat(AvisosDePrecio.All))
        {
            services.AddScoped<IEntregaDeBandeja>(provider => ActivatorUtilities.CreateInstance<EntregaAvisoDeSolicitud>(provider, notice));
        }

        services.AddScoped<DespachadorDeBandeja>();
        services.AddHostedService<BandejaHostedService>();
        services.AddKnockVigilanciaDeProcesos();
        return services;
    }
}
