using Asp.Versioning;
using Knock.Market.Api.Common.Errors;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Requests.Dtos;
using Knock.Market.Api.Modules.Requests.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Knock.Market.Api.Modules.Requests.Controllers.V1;

/// <summary>
/// Dejar de ser técnico (spec 046, PRO-D01 a PRO-D03): <c>DELETE /api/v1/tecnicos/me</c> con el cuerpo <c>{ confirmacion: "ELIMINAR" }</c>. Quita solo el perfil profesional y conserva la cuenta como cliente.
/// Vive en Requests porque cancela visitas y cotizaciones; la ruta es la del perfil propio. 3 por hora por persona. Nunca se cachea.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tecnicos/me")]
[Authorize]
[PrivateNoStore]
internal sealed class TecnicoPerfilEliminacionController(TechnicianProfileDeletionService service) : BusinessRuleController
{
    public const string DeletionNotAllowedCode = "deletion_not_allowed";

    /// <summary>204 al quitar el perfil; 404 <c>not_a_technician</c> si la cuenta no tiene perfil (también la segunda llamada); 409 <c>deletion_not_allowed</c> con una visita en curso; 422 si falta la confirmación.</summary>
    [HttpDelete]
    [RequestSizeLimit(DeleteTechnicianBody.MaxBodyBytes)]
    [EnableRateLimiting(MarketRateLimits.DeleteTechnicianPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, ProblemJson)]
    public async Task<IActionResult> Delete([FromBody] DeleteTechnicianBody? body, CancellationToken cancellationToken)
    {
        if (body?.Confirmacion != DeleteTechnicianBody.ConfirmationText)
        {
            return Rule(StatusCodes.Status422UnprocessableEntity, ErrorCodes.ValidationFailedCode);
        }

        return await service.DeleteAsync(Subject(), cancellationToken) switch
        {
            TechnicianDeletionStatus.Deleted => NoContent(),
            TechnicianDeletionStatus.NotAllowed => Rule(StatusCodes.Status409Conflict, DeletionNotAllowedCode),
            _ => Rule(StatusCodes.Status404NotFound, ErrorCodes.NotATechnicianCode),
        };
    }
}
