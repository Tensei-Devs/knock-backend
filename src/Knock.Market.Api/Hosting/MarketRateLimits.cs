using Knock.Hosting.Http;
using Knock.Hosting.RateLimiting;
using Knock.Market.Api.Common.Errors;

namespace Knock.Market.Api.Hosting;

/// <summary>Políticas por nombre de Mercado. El limitador (Redis compartido, respaldo por copia, 429) vive en <c>Knock.Hosting</c> (spec 055, etapa 2).</summary>
internal static class MarketRateLimits
{
    public const string WaitlistPolicy = "waitlist";

    /// <summary>Crear solicitudes: 10 por hora por persona (spec 020, §5), además del límite general.</summary>
    public const string CreateRequestPolicy = "solicitudes-crear";
    /// <summary>Cancelar solicitudes: 10 por hora por persona (spec 029, R-14).</summary>
    public const string CancelRequestPolicy = "solicitudes-cancelar";
    /// <summary>Ampliar la búsqueda: 10 por hora por persona (spec 048, R-17).</summary>
    public const string ExtendRequestPolicy = "solicitudes-ampliar";
    /// <summary>Referencia de mercado: 30 por minuto por persona (spec 048, R-17).</summary>
    public const string MarketReferencePolicy = "cotizaciones-referencia";
    public const string QuotePolicy = "quotes";
    public const string CompareQuotesPolicy = "cotizaciones-comparar";
    public const string ChooseQuotePolicy = "cotizaciones-elegir";
    public const string ArrivalPolicy = "visitas-llegada";
    public const string TrustPolicy = "tecnicos-confianza";

    /// <summary>Servicios del técnico: 30 por minuto por persona (spec 047, R-20).</summary>
    public const string ServicesPolicy = "tecnicos-servicios";

    /// <summary>Rutas de administración del panel (spec 045): 60 por minuto por IP; el token del panel no pasa por el esquema de la app, así que el sub aún no está disponible en el limitador.</summary>
    public const string AdminPolicy = "admin-catalogo";

    /// <summary>Ocultar y mostrar opiniones desde el panel: 30 por minuto por IP (spec 061, R-08); como las demás rutas de <c>/admin</c> de Mercado, el token del panel aún no deja el <c>sub</c> al limitador.</summary>
    public const string AdminReviewsPolicy = "admin-opiniones";

    /// <summary>Opiniones y reputación: 30 por minuto por persona (spec 051, R-20).</summary>
    public const string ReviewsPolicy = "opiniones";

    /// <summary>Agenda del técnico: 60 por minuto por persona (spec 050, VIS-02).</summary>
    public const string AgendaPolicy = "agenda-tecnico";

    /// <summary>Reprogramar, responder, cancelar y cliente ausente: 20 por minuto por persona (spec 050).</summary>
    public const string VisitChangePolicy = "visitas-cambios";

    /// <summary>Cotización final y ajustes de precio (spec 049, §5).</summary>
    public const string FinalQuotePolicy = "visitas-cotizacion-final";
    public const string FinalQuoteDecisionPolicy = "visitas-cotizacion-final-decision";
    public const string PriceAdjustmentPolicy = "cotizaciones-ajuste-precio";
    public const string AdjustmentDecisionPolicy = "ajustes-decision";

    /// <summary>Registro como técnico: 5 por hora por persona (spec 046, R-52).</summary>
    public const string RegisterTechnicianPolicy = "tecnicos-registro";

    /// <summary>Eliminar el perfil de técnico: 3 por hora por persona (spec 046, PRO-D03).</summary>
    public const string DeleteTechnicianPolicy = "tecnicos-eliminar";

    /// <summary>Mapa y Explorar: 60 por minuto por IP (spec 046, R-52); son públicos.</summary>
    public const string MapPolicy = "tecnicos-mapa";
    public const string ExplorePolicy = "tecnicos-explorar";

    /// <summary>Asistente de IA: 10 por minuto por persona en rutas que llaman al modelo y 60 en las de consulta (spec 052, §5).</summary>
    public const string AssistantAiPolicy = "asistente-ia";
    public const string AssistantReadPolicy = "asistente-consulta";

    /// <summary>Límite por IP: política global, estricta para <c>/api/v{n}/auth/*</c> y propia para <c>/health/ready</c>.</summary>
    public static IServiceCollection AddKnockRateLimiting(this IServiceCollection services) =>
        services.AddKnockRateLimiting(new KnockRateLimitingOptions
        {
            ServiceName = "market",
            StrictAuth = true,
            WriteTooManyRequestsAsync = context => ProblemResponses.WriteAsync(context, StatusCodes.Status429TooManyRequests, "Too Many Requests", ErrorCodes.RateLimitedCode),
            ConfigurePolicies = policies => policies
                .PerSubject(WaitlistPolicy, 5, TimeSpan.FromHours(1))
                .PerSubject(CreateRequestPolicy, 10, TimeSpan.FromHours(1))
                .PerSubject(CancelRequestPolicy, 10, TimeSpan.FromHours(1))
                .PerSubject(ExtendRequestPolicy, 10, TimeSpan.FromHours(1))
                .PerSubject(MarketReferencePolicy, 30, TimeSpan.FromMinutes(1))
                .PerSubject(QuotePolicy, 3, TimeSpan.FromMinutes(1))
                .PerSubject(CompareQuotesPolicy, 60, TimeSpan.FromMinutes(1))
                .PerSubject(ChooseQuotePolicy, 10, TimeSpan.FromMinutes(1))
                .PerSubject(ArrivalPolicy, 5, TimeSpan.FromMinutes(1))
                .PerSubject(TrustPolicy, 30, TimeSpan.FromMinutes(1))
                .PerSubject(ServicesPolicy, 30, TimeSpan.FromMinutes(1))
                .PerSubject(ReviewsPolicy, 30, TimeSpan.FromMinutes(1))
                .PerClient(AdminPolicy, AdminPolicy, 60, TimeSpan.FromMinutes(1))
                .PerClient(AdminReviewsPolicy, AdminReviewsPolicy, 30, TimeSpan.FromMinutes(1))
                .PerSubject(AgendaPolicy, 60, TimeSpan.FromMinutes(1))
                .PerSubject(VisitChangePolicy, 20, TimeSpan.FromMinutes(1))
                .PerSubject(FinalQuotePolicy, 10, TimeSpan.FromMinutes(1))
                .PerSubject(FinalQuoteDecisionPolicy, 20, TimeSpan.FromMinutes(1))
                .PerSubject(PriceAdjustmentPolicy, 10, TimeSpan.FromMinutes(1))
                .PerSubject(AdjustmentDecisionPolicy, 20, TimeSpan.FromMinutes(1))
                .PerSubject(RegisterTechnicianPolicy, 5, TimeSpan.FromHours(1))
                .PerSubject(DeleteTechnicianPolicy, 3, TimeSpan.FromHours(1))
                .PerClient(MapPolicy, MapPolicy, 60, TimeSpan.FromMinutes(1))
                .PerClient(ExplorePolicy, ExplorePolicy, 60, TimeSpan.FromMinutes(1))
                .PerSubject(AssistantAiPolicy, 10, TimeSpan.FromMinutes(1))
                .PerSubject(AssistantReadPolicy, 60, TimeSpan.FromMinutes(1)),
        });
}
