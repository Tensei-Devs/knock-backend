using Knock.Hosting.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Knock.Hosting.Mvc;

/// <summary>
/// Revisión común de las entradas ya enlazadas (KNOCK-266), antes de los validadores de cada campo (se registra primero, así que corre primero): cuerpo, consulta, ruta y cabeceras sin caracteres de control,
/// sin claves de objeto que empiecen con <c>$</c> o lleven <c>.</c>, y con topes de elementos y de profundidad. Responde 422 con <c>errors</c> (campo a motivo
/// genérico) sin ejecutar la acción y sin repetir jamás el valor recibido.
/// </summary>
public sealed class InputGuardFilter(string? code) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var credentials = context.ActionDescriptor.Parameters
            .OfType<ControllerParameterDescriptor>()
            .Where(parameter => parameter.ParameterInfo.IsDefined(typeof(OpaqueCredentialAttribute), inherit: false))
            .Select(parameter => parameter.Name)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var (name, value) in context.ActionArguments.Where(argument => !credentials.Contains(argument.Key)))
        {
            foreach (var path in InputGuard.Inspect(name, value))
            {
                errors[path] = [InputGuard.Reason];
            }
        }

        if (errors.Count == 0)
        {
            await next();
            return;
        }

        var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        context.HttpContext.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status422UnprocessableEntity,
            Title = "One or more validation errors occurred.",
        };
        if (code is not null)
        {
            problem.Extensions["code"] = code;
        }

        problem.Extensions["errors"] = errors;
        await problems.WriteAsync(new ProblemDetailsContext { HttpContext = context.HttpContext, ProblemDetails = problem });
        context.Result = new EmptyResult();
    }
}

/// <summary>Registro del filtro común de entradas.</summary>
public static class InputGuardFilterExtensions
{
    /// <summary>Agrega el filtro con el <c>code</c> de error del servicio (o <see langword="null"/> si el servicio no lo escribe).</summary>
    public static void AddKnockInputGuard(this IList<IFilterMetadata> filters, string? code)
    {
        ArgumentNullException.ThrowIfNull(filters);
        filters.Add(new InputGuardFilter(code));
    }
}
