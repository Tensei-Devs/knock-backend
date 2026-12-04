using Asp.Versioning;
using Knock.Market.Api.Common.Errors;
using Knock.Market.Api.Common.Moderation;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Tecnicos.Controllers;
using Knock.Market.Api.Modules.Tecnicos.Domain;
using Knock.Market.Api.Modules.Tecnicos.Dtos;
using Knock.Market.Api.Modules.Tecnicos.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Knock.Market.Api.Modules.Tecnicos.Controllers.V1;

/// <summary>
/// Técnicos (spec 046). Recibe, valida el formato y delega en los servicios; no toca MongoDB. Las respuestas con datos propios no se cachean
/// (<c>Cache-Control: private, no-store</c>).
/// </summary>
[ApiController]
[TextModerationProblems]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/tecnicos")]
internal sealed class TecnicosController(TechnicianRegistrationService registration, TechnicianProfileService profiles, TechnicianLookupService lookup,
    TechnicianWorkPhotoService workPhotos, TechnicianBlockFilter blocks)
    : ControllerBase
{
    private const string _problemJson = TechnicianProblems.ProblemJson;

    /// <summary>Registra a la persona del token como técnico (TEC-01): nace <c>activo</c>, sin verificación y con «Disponible hoy» apagado.</summary>
    [HttpPost]
    [Authorize]
    [RequestSizeLimit(RegisterTechnicianBody.MaxBodyBytes)]
    [EnableRateLimiting(MarketRateLimits.RegisterTechnicianPolicy)]
    [ProducesResponseType<TechnicianResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, _problemJson)]
    public async Task<IActionResult> Register([FromBody] RegisterTechnicianBody body, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "private, no-store";
        var subject = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(subject))
        {
            return Unauthorized();
        }

        var outcome = await registration.RegisterAsync(subject, body, cancellationToken);
        return outcome.Status switch
        {
            RegisterTechnicianStatus.Created => Created(new Uri($"/api/v1/tecnicos/{outcome.Technician!.Id}", UriKind.Relative), outcome.Technician),
            RegisterTechnicianStatus.AlreadyTechnician => Rule(StatusCodes.Status409Conflict, TechnicianRules.AlreadyTechnicianCode),
            RegisterTechnicianStatus.TradeInvalid => Rule(StatusCodes.Status422UnprocessableEntity, ErrorCodes.TradeInvalidCode, "oficios"),
            _ => Rule(StatusCodes.Status422UnprocessableEntity, ErrorCodes.ColoniaNotFoundCode, "coloniaId"),
        };
    }

    /// <summary>
    /// Perfil de un técnico (TEC-05): sin sesión, solo el resumen; con sesión válida, también el detalle. Un técnico que no existe o está oculto responde
    /// 404 <c>technician_not_found</c>.
    /// </summary>
    [HttpGet("{id}")]
    [AllowAnonymous]
    [ProducesResponseType<TechnicianProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, _problemJson)]
    public async Task<IActionResult> Profile([FromRoute] TechnicianIdRoute route, CancellationToken cancellationToken)
    {
        var viewer = User.FindFirst("sub")?.Value;
        var signedIn = !string.IsNullOrWhiteSpace(viewer);
        Response.Headers.CacheControl = "private, no-store";
        if (await blocks.IsHiddenAsync(viewer, route.Id!, cancellationToken))
        {
            return Rule(StatusCodes.Status404NotFound, TechnicianRules.TechnicianNotFoundCode);
        }

        var profile = await profiles.GetAsync(MongoDB.Bson.ObjectId.Parse(route.Id), signedIn, cancellationToken);
        return profile is null ? Rule(StatusCodes.Status404NotFound, TechnicianRules.TechnicianNotFoundCode) : Ok(profile);
    }

    /// <summary>Sugerencias de oficios y negocios mientras se escribe (TEC-03): hasta 8, públicas y sin registrar el texto.</summary>
    [HttpGet("autocompletar")]
    [AllowAnonymous]
    [ProducesResponseType<AutocompleteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, _problemJson)]
    public async Task<IActionResult> Autocomplete([FromQuery] AutocompleteQuery query, CancellationToken cancellationToken)
    {
        var viewer = User.FindFirst("sub")?.Value;
        Response.Headers.CacheControl = string.IsNullOrWhiteSpace(viewer) ? "public, max-age=30" : "private, no-store";
        return Ok(await lookup.AutocompleteAsync(query.Q!, viewer, cancellationToken));
    }

    /// <summary>
    /// Busca técnicos por filtros, orden y cursor (TEC-02, spec 046, R-04): solo técnicos <c>activo</c> y visibles; es pública y la
    /// respuesta no se cachea (ninguna clave lleva datos de otra persona). <c>radioKm</c> es 3, 5, 8 o 12; por defecto devuelve 20 técnicos
    /// (máx. 50) y el cursor de la página siguiente; un cursor mal formado o <c>limite</c> fuera de rango responde 422.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<TechnicianListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, _problemJson)]
    public async Task<IActionResult> List([FromQuery] TechnicianListQuery query, CancellationToken cancellationToken)
    {
        var outcome = await lookup.SearchAsync(query, User.FindFirst("sub")?.Value, cancellationToken);
        return outcome.Status switch
        {
            TechnicianListStatus.Ok => Ok(outcome.Response),
            TechnicianListStatus.OficioInvalid => Rule(StatusCodes.Status422UnprocessableEntity, ErrorCodes.TradeInvalidCode, "oficio"),
            TechnicianListStatus.ColoniaNotFound => Rule(StatusCodes.Status422UnprocessableEntity, ErrorCodes.ColoniaNotFoundCode, "colonia"),
            TechnicianListStatus.MissingPosition => Rule(StatusCodes.Status422UnprocessableEntity, TechnicianRules.MissingPositionCode, "lat"),
            _ => Rule(StatusCodes.Status422UnprocessableEntity, TechnicianRules.MissingPositionCode, "lat"),
        };
    }

    /// <summary>Dice si el técnico atiende la colonia de la persona (TEC-06). 404 si el técnico no existe o está oculto; 422 si la colonia no está en el catálogo.</summary>
    [HttpGet("{id}/llega-a-mi-colonia")]
    [Authorize]
    [ProducesResponseType<CoverageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, _problemJson)]
    public async Task<IActionResult> Coverage([FromRoute] TechnicianIdRoute route, [FromQuery] CoverageQuery query, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "private, no-store";
        if (await blocks.IsHiddenAsync(User.FindFirst("sub")?.Value, route.Id!, cancellationToken))
        {
            return Rule(StatusCodes.Status404NotFound, TechnicianRules.TechnicianNotFoundCode);
        }

        var outcome = await lookup.CoverageAsync(MongoDB.Bson.ObjectId.Parse(route.Id), query.Colonia!, cancellationToken);
        return outcome.Status switch
        {
            CoverageStatus.Found => Ok(new CoverageResponse(outcome.Atiende)),
            CoverageStatus.TechnicianNotFound => Rule(StatusCodes.Status404NotFound, TechnicianRules.TechnicianNotFoundCode),
            _ => Rule(StatusCodes.Status422UnprocessableEntity, ErrorCodes.ColoniaNotFoundCode, "colonia"),
        };
    }

    /// <summary>
    /// Fotos de trabajos terminados que el cliente permitió publicar y que pasaron la moderación (TEC-07), por cursor (20 por defecto, máx. 50). 404 si el técnico
    /// no existe o está oculto; el servidor guarda cada página 1 minuto.
    /// </summary>
    [HttpGet("{id}/fotos-trabajos")]
    [Authorize]
    [ProducesResponseType<WorkPhotoListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, _problemJson)]
    public async Task<IActionResult> WorkPhotos([FromRoute] TechnicianIdRoute route, [FromQuery] WorkPhotoQuery query, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "private, no-store";
        if (await blocks.IsHiddenAsync(User.FindFirst("sub")?.Value, route.Id!, cancellationToken))
        {
            return Rule(StatusCodes.Status404NotFound, TechnicianRules.TechnicianNotFoundCode);
        }

        var photos = await workPhotos.ListAsync(MongoDB.Bson.ObjectId.Parse(route.Id), query, cancellationToken);
        return photos is null ? Rule(StatusCodes.Status404NotFound, TechnicianRules.TechnicianNotFoundCode) : Ok(photos);
    }

    private ObjectResult Rule(int status, string code, string? field = null) => TechnicianProblems.Rule(this, status, code, field);
}
