using Asp.Versioning;
using Knock.Messaging.Api.Hosting;
using Knock.Messaging.Api.Modules.Conversaciones.Dtos;
using Knock.Messaging.Api.Modules.Conversaciones.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Messaging.Api.Modules.Conversaciones.Controllers.V1;

/// <summary>Resuelve la contraparte de un participante para la operación de bloqueo de Identidad (spec 066).</summary>
[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = InternalNoticeAuthentication.Policy)]
[PrivateNoStore]
[Route("api/v{version:apiVersion}/interno/conversaciones/{conversacionId}/contraparte")]
internal sealed class InternoContraparteController(ConversacionService service) : ControllerBase
{
    private const string _permission = "conversacion_contraparte";

    [HttpGet]
    [ProducesResponseType<ContraparteInterna>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Get(string conversacionId, CancellationToken cancellationToken)
    {
        var subject = User.FindFirst("usuarioId")?.Value;
        if (subject is not { Length: > 0 and <= 64 }
            || !string.Equals(User.FindFirst("iss")?.Value, InternalNoticeAuthentication.IdentityIssuer, StringComparison.Ordinal)
            || !InternalNoticeAuthentication.PermissionsOf(User).Contains(_permission))
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                extensions: new Dictionary<string, object?> { ["code"] = InternalNoticeAuthentication.ServiceNotAllowedCode });
        }

        return Ok(await service.GetCounterpartAsync(subject, conversacionId, cancellationToken));
    }
}
