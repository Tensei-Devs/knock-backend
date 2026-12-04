using Knock.Hosting.Http;
using Microsoft.AspNetCore.Cors.Infrastructure;

namespace Knock.Gateway.Hosting.AppCheck;

/// <summary>
/// Observa las rutas de la app, las de la política CORS <c>knock</c> (spec 065, R-02, R-03 y R-07): cuenta un resultado y, en <c>observe</c>, siempre deja pasar la petición
/// sin tocar la respuesta. En <c>enforce</c> (R-14) rechaza con 403 las que no traen un token válido; sin llaves para comprobarlo, pasa. Quedan fuera el panel, la salud, las rutas internas (no tienen esa política), <c>/hubs/chat</c> y <c>OPTIONS</c>.
/// </summary>
internal sealed class AppCheckMiddleware(RequestDelegate next, AppCheckVerifier verifier, AppCheckRecorder recorder, AppCheckSettings settings)
{
    /// <summary>403 y no 401: la app trata un 401 como sesión vencida.</summary>
    public const string RequiredCode = "app_check_required";

    private static readonly PathString _chat = new("/hubs/chat");

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (AppRoute(context) is { } route)
        {
            var result = await ObserveAsync(context, route);
            if (settings.Enforce && result is not (AppCheckResult.Valid or AppCheckResult.NoVerifier))
            {
                await ProblemResponses.WriteAsync(context, StatusCodes.Status403Forbidden, "Forbidden", RequiredCode);
                return;
            }
        }

        await next(context);
    }

    private static string? AppRoute(HttpContext context)
    {
        if (HttpMethods.IsOptions(context.Request.Method)
            || context.Request.Path.StartsWithSegments(_chat, StringComparison.OrdinalIgnoreCase)
            || context.GetEndpoint() is not RouteEndpoint endpoint
            || endpoint.Metadata.GetMetadata<IEnableCorsAttribute>()?.PolicyName != CorsExtensions.PolicyName)
        {
            return null;
        }

        return endpoint.RoutePattern.RawText;
    }

    private async Task<string> ObserveAsync(HttpContext context, string route)
    {
        var result = await ClassifyAsync(context);
        try
        {
            recorder.Record(result, route);
        }
        // R-07: ninguna falla al contar llega a la petición.
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Sin registro a propósito (CA-11): la petición sigue igual.
        }

        return result;
    }

    private async Task<string> ClassifyAsync(HttpContext context)
    {
        try
        {
            return await verifier.ClassifyAsync(context.Request.Headers[AppCheckExtensions.HeaderName]);
        }
        // R-07: una excepción de la comprobación se cuenta como sin_verificador.
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return AppCheckResult.NoVerifier;
        }
    }
}
