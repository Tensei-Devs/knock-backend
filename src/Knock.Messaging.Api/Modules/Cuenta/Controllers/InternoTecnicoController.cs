using Asp.Versioning;
using Knock.Messaging.Api.Hosting;
using Knock.Messaging.Api.Modules.Conversaciones.Domain;
using Knock.Messaging.Api.Modules.Cuenta.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Messaging.Api.Modules.Cuenta.Controllers;

/// <summary>
/// Entrega interna de <c>TecnicoEliminado</c> de Mercado (spec 046, PRO-D01): cierra en solo lectura las conversaciones de la persona como técnica y avisa a los clientes con <c>tecnico_no_disponible</c>; las
/// conversaciones donde es cliente siguen abiertas. Solo la llama Mercado con su token de servicio (permiso <c>tecnico-eliminado</c>, claim <c>usuarioId</c> igual a la ruta); el gateway no la enruta. Nunca se cachea.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = InternalNoticeAuthentication.Policy)]
[PrivateNoStore]
[Route("api/v{version:apiVersion}/interno/tecnicos/{usuarioId}")]
internal sealed class InternoTecnicoController(CuentaEliminadaService service) : ControllerBase
{
    public const string Permission = "tecnico-eliminado";
    private const string _problemJson = "application/problem+json";

    /// <summary>Responde 202 cuando las conversaciones del técnico ya están cerradas (repetirlo no cambia nada).</summary>
    [HttpPost("eliminado")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, _problemJson)]
    public async Task<IActionResult> TechnicianDeleted(string usuarioId, CancellationToken cancellationToken)
    {
        if (!InternalNoticeAuthentication.IsCallerFor(User, usuarioId, InternalNoticeAuthentication.MarketIssuer, Permission))
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                extensions: new Dictionary<string, object?> { ["code"] = InternalNoticeAuthentication.ServiceNotAllowedCode });
        }

        await service.CloseConversationsAsync(usuarioId, ConversacionRoles.Tecnico, cancellationToken);
        return Accepted();
    }
}
