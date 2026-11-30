using Asp.Versioning;
using Knock.Messaging.Api.Hosting;
using Knock.Messaging.Api.Modules.Conversaciones.Dtos;
using Knock.Messaging.Api.Modules.Conversaciones.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Messaging.Api.Modules.Conversaciones.Controllers.V1;

/// <summary>
/// Texto de una conversación para el asistente (spec 052, enmienda 2026-11-30): solo la llama Mercado con su token de servicio (permiso <c>conversacion_texto</c>); el gateway no la enruta. La persona
/// viaja en el claim firmado <c>usuarioId</c>, nunca en la ruta ni en la consulta. Sin caché y sin registrar su contenido.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = InternalNoticeAuthentication.Policy)]
[PrivateNoStore]
[Route("api/v{version:apiVersion}/interno/conversaciones/{conversacionId}/texto")]
internal sealed class InternoTextoController(TextoParaAsistenteService service) : ControllerBase
{
    public const string TextPermission = "conversacion_texto";
    private const string _problemJson = "application/problem+json";

    /// <summary>200 con los mensajes; 401 sin credencial válida; 403 <c>service_not_allowed</c> si el emisor no es Mercado, falta el permiso o la persona; 404 uniforme.</summary>
    [HttpGet]
    [ProducesResponseType<TextoDeConversacionInterno>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, _problemJson)]
    public async Task<IActionResult> Get(string conversacionId, CancellationToken cancellationToken)
    {
        var subject = User.FindFirst(InternoExportacionController.PersonClaim)?.Value;
        if (subject is not { Length: > 0 and <= InternoExportacionController.MaxPersonLength }
            || !string.Equals(User.FindFirst("iss")?.Value, InternalNoticeAuthentication.MarketIssuer, StringComparison.Ordinal)
            || !InternalNoticeAuthentication.PermissionsOf(User).Contains(TextPermission))
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                extensions: new Dictionary<string, object?> { ["code"] = InternalNoticeAuthentication.ServiceNotAllowedCode });
        }

        return Ok(await service.LeerAsync(subject, conversacionId, cancellationToken));
    }
}
