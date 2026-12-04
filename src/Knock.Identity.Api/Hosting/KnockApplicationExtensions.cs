// jscpd:ignore-start -- EXC-015
using Knock.Hosting.ForwardedHeaders;
using Knock.Hosting.Health;
using Knock.Hosting.Http;
using Knock.Hosting.Logging;
using Knock.Hosting.Mvc;
using Knock.Hosting.Observability;
using Knock.Hosting.Procesos;
using Knock.Hosting.Security;
using Microsoft.Extensions.Options;
using Serilog;

namespace Knock.Identity.Api.Hosting;

internal static class KnockApplicationExtensions
{
    public static WebApplicationBuilder AddKnockApi(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddKnockLogging(builder.Configuration, typeof(KnockApplicationExtensions).Assembly)
            .AddControllers(options =>
            {
                options.Filters.AddKnockInputGuard(null);
                options.Filters.Add<ValidationFilter>();
            })
            .AddInternalControllers();
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, IdentityJsonSerializerContext.Default));
        builder.AddKnockSecurity();
        builder.Services
            .AddKnockProblemDetails(new KnockProblemDetailsOptions { W3CTraceId = false })
            .AddExceptionHandler<DomainExceptionHandler>()
            .AddKnockValidation()
            .AddKnockForwardedHeaders()
            .AddKnockRateLimiting()
            .AddKnockApiVersioning()
            .AddKnockAuthentication()
            .AddKnockOpenApi()
            .AddKnockData()
            .AddKnockModules(builder.Configuration)
            .AddKnockObservability(builder.Configuration, builder.Environment, typeof(KnockApplicationExtensions).Assembly, "knock-api", ProcesosMetrics.MeterName);
        return builder;
    }

    public static WebApplication UseKnockApi(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseKnockSecurityHeaders(new SecurityHeadersOptions { RelaxContentSecurityPolicyForApiDocsInDevelopment = true });
        app.UseExceptionHandler();
        // Una respuesta de error sin cuerpo (404 de una ruta inexistente, 405…) sale como ProblemDetails igual que las excepciones (spec 002, R-03).
        app.UseStatusCodePages();
        app.UseSerilogRequestLogging(LoggingExtensions.ConfigureRequestLogging);
        var securedTransport = !app.Environment.IsDevelopment();
        if (securedTransport)
        {
            app.UseHsts();
        }

        if (securedTransport && app.Services.GetRequiredService<IOptions<SecuritySettings>>().Value.Https.RedirectPort is not null)
        {
            app.UseHttpsRedirection();
        }

        app.UseKnockCors(CorsOptions(app.Services.GetRequiredService<IOptions<SecuritySettings>>().Value.Cors));
        // Conserva el encabezado de las rutas privadas también cuando el limitador o la autorización cortan antes del controlador.
        app.Use((context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<PrivateNoStoreAttribute>() is not null)
            {
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.CacheControl = PrivateNoStoreAttribute.Value;
                    return Task.CompletedTask;
                });
            }

            return next(context);
        });
        // La autenticación va antes del limitador para que las políticas por persona (spec 039) lean el `sub`; el 401 lo produce la autorización.
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseMiddleware<RequestBodyLimitMiddleware>();
        app.UseKnockJsonCompression("/api/v1/panel");
        app.UseAuthorization();
        // /health: vida (spec 001, igual que el gateway y Messaging); /health/ready: dependencias de datos (spec 003).
        app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "identidad" }));
        app.MapKnockReadiness();
        app.MapKnockOpenApi(app.Environment);
        app.MapControllers();
        return app;
    }

    /// <summary>Los orígenes y la vigencia del preflight salen de <c>Security:Cors</c>; los encabezados de petición que concede este servicio son los de su contrato.</summary>
    private static KnockCorsOptions CorsOptions(CorsSettings cors) =>
        new(cors.AllowedOrigins, cors.PreflightMaxAge, ["Authorization", "Content-Type", "X-Correlation-Id", "Idempotency-Key", "If-Match"]);
}
// jscpd:ignore-end
