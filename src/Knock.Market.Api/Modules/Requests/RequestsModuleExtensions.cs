using Knock.Contracts.Moderation;
using Knock.Hosting.Data;
using Knock.Hosting.Procesos;
using Knock.Market.Api.Common.Accounts;
using Knock.Market.Api.Common.Bandeja;
using Knock.Market.Api.Common.Crypto;
using Knock.Market.Api.Common.TareasProgramadas;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Requests.Data;
using Knock.Market.Api.Modules.Requests.Domain;
using Knock.Market.Api.Modules.Requests.Services;
using Knock.Market.Api.Modules.Requests.Validators;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Requests;

/// <summary>Registro del módulo Requests. Solo esta clase y <see cref="IRequestsApi"/> son públicas; el resto del módulo es internal.</summary>
public static class RequestsModuleExtensions
{
    /// <summary>Nombre del módulo y clave de su base (<c>Mongo:Databases:Requests</c>).</summary>
    public const string ModuleKey = "Requests";

    public static IServiceCollection AddRequestsModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        AddRequestsOptions(services);
        services.AddKnockMongoDatabase(ModuleKey);
        services.AddScoped<ITareasProgramadasStore>(provider => new TareasProgramadasStore(provider.GetRequiredKeyedService<IMongoDatabase>(ModuleKey)));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ITechnicianDirectory, MongoTechnicianDirectory>();
        services.AddScoped<IQuoteRequestReader, MongoQuoteRequestReader>();
        services.AddScoped<QuoteValidator>();
        services.AddScoped<INoteModerator, ContentNoteModerator>();
        services.AddScoped<IQuoteWriter, QuoteStore>();
        services.AddScoped<QuoteStore>();
        services.AddScoped<MyQuotesService>();
        services.AddSingleton<MarketReferenceCache>();
        services.AddScoped<MarketReferenceStore>();
        services.AddScoped<MarketReferenceService>();
        services.AddScoped<QuoteService>();
        services.AddOptions<FieldEncryptionOptions>().BindConfiguration(FieldEncryptionOptions.SectionName);
        services.AddSingleton<FieldCipher>();
        services.AddScoped<IOutbox, MongoOutbox>();
        services.AddScoped<IDestinatariosDeAviso, DestinatariosDeAvisoStore>();
        services.AddScoped<CandidatosStore>();
        services.AddScoped<EnviosStore>();
        services.AddScoped<BlockProjectionStore>();
        services.AddScoped<IBlockLookup>(provider => provider.GetRequiredService<BlockProjectionStore>());
        services.AddScoped<BlockEventService>();
        services.AddScoped<BandejaService>();
        services.AddScoped<RepartoStore>();
        services.AddScoped<RepartoService>();
        services.AddScoped<IManejadorDeTarea, RepartirOleada>();
        services.AddScoped<IManejadorDeTarea, RevisarOleada>();
        services.AddScoped<TareasProgramadasStore>(provider => new TareasProgramadasStore(provider.GetRequiredKeyedService<IMongoDatabase>(ModuleKey)));
        services.AddScoped<VencerSolicitud>();
        services.AddScoped<IManejadorDeTarea>(provider => provider.GetRequiredService<VencerSolicitud>());
        services.AddScoped<BarrerVencidas>();
        services.AddScoped<IManejadorDeTarea>(provider => provider.GetRequiredService<BarrerVencidas>());
        services.AddScoped<RequestsStore>();
        services.AddScoped<CierreDeSolicitudStore>();
        services.AddScoped<CierreDeSolicitudService>();
        // Fotos: adaptador sobre IMediaApi (spec 032); la moderación falla cerrado hasta que llegue el servicio real (spec 013). Las pruebas los sustituyen por dobles.
        services.TryAddScoped<IRequestPhotos, MediaRequestPhotos>();
        services.TryAddSingleton<IContentModerator, UnavailableContentModerator>();
        services.AddScoped<SolicitudService>();
        services.AddSingleton<VisitCodeFactory>();
        services.AddScoped<ChoiceStore>();
        services.AddScoped<HistoryStore>();
        services.AddScoped<HistoryService>();
        services.AddScoped<QuoteComparisonService>();
        services.AddScoped<ConversationPermissionStore>();
        services.AddScoped<ConversationPermissionService>();
        services.AddScoped<ChooseQuoteService>();
        services.AddScoped<IBandejaStore>(provider => new BandejaStore(provider.GetRequiredKeyedService<IMongoDatabase>(ModuleKey)));
        services.AddScoped<IConsultaDeAlertas>(provider => new ConsultaDeAlertasMongo(provider.GetRequiredKeyedService<IMongoDatabase>(ModuleKey)));
        services.AddScoped<VisitStore>();
        services.AddScoped<AccountEventStore>();
        services.AddScoped<AccountEventService>();
        services.AddScoped<VisitService>();
        services.AddScoped<ArrivalService>();
        services.AddScoped<TrustNoticeService>();
        services.AddScoped<VisitScheduleStore>();
        services.AddScoped<VisitScheduleService>();
        services.AddScoped<VisitCloseStore>();
        services.AddScoped<VisitCloseService>();
        // Fotos del trabajo terminado: adaptador sobre IMediaApi (spec 032); falla cerrado si el módulo de archivos no responde.
        services.TryAddScoped<IVisitPhotos, MediaVisitPhotos>();
        services.AddScoped<IVisitPhotoPublication, VisitPhotoPublication>();
        services.AddScoped<NotFinishedReportReadService>();
        services.AddScoped<IManejadorDeTarea, VencerPropuestaDeReprogramacion>();
        services.AddScoped<IManejadorDeTarea, RecordarVisita>();
        services.AddScoped<FinalQuoteStore>();
        services.AddScoped<FinalQuoteService>();
        services.AddScoped<IManejadorDeTarea, VencerCotizacionFinal>();
        services.AddScoped<IManejadorDeTarea, VencerAjuste>();
        services.AddScoped<TechnicianAccessStore>();
        services.AddScoped<IRequestsApi, RequestsApi>();
        return services.AddAccountDataAndDemoServices();
    }

    /// <summary>Opciones del módulo: cada sección se valida al arrancar (valores históricos por omisión) para que una configuración inválida no llegue a una petición.</summary>
    private static void AddRequestsOptions(IServiceCollection services)
    {
        services.AddOptions<OleadasOptions>()
            .BindConfiguration(OleadasOptions.SectionName)
            .Validate(options => options.IsValid(), "Oleadas values must be positive and MejorOrdenados + 2 must not exceed TamanoOleada.")
            .ValidateOnStart();
        services.AddOptions<SolicitudesOptions>()
            .BindConfiguration(SolicitudesOptions.SectionName)
            .Validate(options => options.IsValid(), "Solicitudes:HorasVencimiento must be 1 to 168 and Solicitudes:MinutosBarrido 1 to 1440.")
            .ValidateOnStart();
        services.AddOptions<QuotePricingOptions>()
            .BindConfiguration(QuotePricingOptions.SectionName)
            .Validate(options => options.IsValid(), "Requests:Pricing amounts must be positive with MinAmount <= MaxAmount and VisitFeeMin <= VisitFeeMax.")
            .ValidateOnStart();
        services.AddOptions<FinalQuoteOptions>()
            .BindConfiguration(FinalQuoteOptions.SectionName)
            .Validate(options => options.IsValid(), "Requests:FinalQuote values must be positive with MinPrice <= MaxPrice and a positive MinRaise.")
            .ValidateOnStart();
    }

    private static IServiceCollection AddAccountDataAndDemoServices(this IServiceCollection services)
    {
        services.AddScoped<AccountDataStore>();
        services.AddScoped<AccountDataService>();
        services.AddScoped<TechnicianProfileDeletionService>();
        services.AddScoped<IDeletedAccountStore, DeletedAccountStore>();
        services.AddScoped<IAccountEraser, RequestsAccountEraser>();
        services.AddScoped<EraseDeletedAccount>(provider => provider.GetRequiredService<AccountDataService>().AccountDeletedAsync);
        services.AddScoped<DeletedAccountsSweeper>();
        services.AddScoped<IManejadorDeTarea, BarrerCuentasEliminadas>();
        services.AddScoped<DemoTechnicianStore>();
        services.AddScoped<DemoTechnicianSeeder>();
        services.AddScoped<DemoRequestStore>();
        services.AddScoped<DemoRequestSeeder>();
        services.AddHostedService<DemoTechnicianStartup>();
        return services;
    }
}
