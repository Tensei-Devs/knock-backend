using Asp.Versioning;
using Knock.Identity.Api.Hosting;
using Knock.Identity.Api.Modules.Account.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Knock.Identity.Api.Modules.Account.Controllers.V1;

/// <summary>Recuperaciones de acceso de la propia cuenta (spec 039, SEL-03).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/me/recuperaciones")]
[Authorize]
internal sealed class MeRecuperacionesController(RecoveryRejectionService rejection) : AccountControllerBase
{
    /// <summary>La ruta no lleva cuerpo: cualquiera que llegue se corta en 1 KiB (413).</summary>
    public const int MaxBodyBytes = 1024;

    /// <summary>
    /// SEL-03. La persona titular rechaza el caso desde el aviso <c>recuperacion_solicitada</c> con su sesión: 204. 401 sin sesión; 404 <c>recovery_not_found</c> si no existe o no es suyo; 409 <c>recovery_not_pending</c> si ya
    /// se ejecutó, venció o se decidió. Deja <c>recuperacion_rechazada_por_titular</c> en la auditoría del panel.
    /// </summary>
    [HttpPost("{id}/rechazo")]
    [EnableRateLimiting(IdentityRateLimits.ReportPolicy)]
    [RequestSizeLimit(MaxBodyBytes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Reject(string id, CancellationToken cancellationToken)
    {
        if (!TryGetCaller(out var sub, out _))
        {
            return UnauthorizedProblem();
        }

        Response.Headers.CacheControl = "private, no-store";
        await rejection.RejectAsync(sub, id, cancellationToken);
        return NoContent();
    }
}
