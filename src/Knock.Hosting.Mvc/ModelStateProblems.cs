using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Knock.Hosting.Mvc;

/// <summary>
/// El 400 automático de <c>[ApiController]</c> (cuerpo con JSON de un tipo incorrecto o mal formado) sin el texto interno de .NET («The JSON value
/// could not be converted to System.String…»): cada campo con error recibe el mismo motivo genérico que el resto de la API (KNOCK-203, H-2; KNOCK-266 lo
/// comparte con Mercado y Mensajería). Nunca repite el valor recibido.
/// </summary>
public static class ModelStateProblems
{
    /// <summary>Motivo genérico de cada campo que no se pudo enlazar.</summary>
    public const string GenericReason = "The value is not valid.";

    public static IServiceCollection AddKnockModelStateProblems(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = Create);
    }

    private static BadRequestObjectResult Create(ActionContext context)
    {
        var sanitized = new ModelStateDictionary();
        foreach (var (key, entry) in context.ModelState)
        {
            var field = FieldOf(key);
            if (entry.Errors.Count > 0 && !sanitized.ContainsKey(field))
            {
                sanitized.AddModelError(field, GenericReason);
            }
        }

        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(context.HttpContext, sanitized, StatusCodes.Status400BadRequest);
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }

    private static string FieldOf(string key)
    {
        var path = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return path is "" or "$" ? "body" : CamelCase(path);
    }

    private static string CamelCase(string path) =>
        string.Join('.', path.Split('.').Select(segment =>
            segment.Length == 0 ? segment : string.Concat(char.ToLowerInvariant(segment[0]).ToString(), segment.AsSpan(1))));
}
