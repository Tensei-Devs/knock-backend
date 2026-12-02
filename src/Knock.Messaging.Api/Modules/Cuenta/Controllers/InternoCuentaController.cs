using Asp.Versioning;
using Knock.Contracts.Accounts;
using Knock.Messaging.Api.Hosting;
using Knock.Messaging.Api.Modules.Cuenta.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Messaging.Api.Modules.Cuenta.Controllers;

/// <summary>
/// Rutas internas de la cuenta eliminada (spec 039, ELI-02; spec 054, TAR-02): solo las llama Identidad con su token de servicio (permiso <c>cuenta-eliminada</c>) y el gateway no las enruta. El token lleva el
/// <c>usuarioId</c> de la persona y debe coincidir con la ruta: un token capturado no sirve para otra persona. Nunca se cachean.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = InternalNoticeAuthentication.Policy)]
[PrivateNoStore]
[Route("api/v{version:apiVersion}/interno/cuentas/{usuarioId}")]
internal sealed class InternoCuentaController(CuentaEliminadaService service) : ControllerBase
{
    public const string Permission = "cuenta-eliminada";
    public const string PersonClaim = "usuarioId";
    public const int MaxPersonLength = 64;
    private const string _problemJson = "application/problem+json";

    /// <summary>Consume <c>CuentaEliminada</c>: responde 202 cuando Mensajería ya borró lo de la persona (repetirlo no cambia nada).</summary>
    [HttpPost("eliminada")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, _problemJson)]
    public async Task<IActionResult> AccountDeleted(string usuarioId, CancellationToken cancellationToken)
    {
        if (NotAllowed(usuarioId) is { } refused)
        {
            return refused;
        }

        await service.EraseAsync(usuarioId, cancellationToken);
        return Accepted();
    }

    /// <summary>Responde <c>{ pendiente: false }</c> solo si Mensajería ya no guarda datos de la persona.</summary>
    [HttpGet("eliminacion/verificacion")]
    [ProducesResponseType<VerificacionDeEliminacion>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, _problemJson)]
    public async Task<IActionResult> Verification(string usuarioId, CancellationToken cancellationToken) =>
        NotAllowed(usuarioId) ?? Ok(await service.VerifyAsync(usuarioId, cancellationToken));

    private ObjectResult? NotAllowed(string usuarioId) =>
        usuarioId.Length is > 0 and <= MaxPersonLength
        && string.Equals(User.FindFirst(PersonClaim)?.Value, usuarioId, StringComparison.Ordinal)
        && string.Equals(User.FindFirst("iss")?.Value, InternalNoticeAuthentication.IdentityIssuer, StringComparison.Ordinal)
        && InternalNoticeAuthentication.PermissionsOf(User).Contains(Permission)
            ? null
            : Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                extensions: new Dictionary<string, object?> { ["code"] = InternalNoticeAuthentication.ServiceNotAllowedCode });
}
