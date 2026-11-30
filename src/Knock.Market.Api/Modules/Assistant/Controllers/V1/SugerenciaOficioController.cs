using Asp.Versioning;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Assistant.Dtos;
using Knock.Market.Api.Modules.Assistant.Services.Vision;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace Knock.Market.Api.Modules.Assistant.Controllers.V1;

/// <summary>Sugerencia de oficio a partir de la foto de la solicitud (spec 067). La persona es la del <c>sub</c> del token y decide: la ruta solo sugiere y nada se cachea.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/asistente")]
[Authorize]
internal sealed class SugerenciaOficioController(SugerenciaOficioService service) : ControllerBase
{
    private const string _problemJson = "application/problem+json";

    /// <summary>Hasta tres oficios sugeridos: <c>azure_vision</c> (modelo preentrenado de Azure más reglas) o <c>sinonimos</c> (reglas).</summary>
    [HttpPost("sugerencia-oficio")]
    [RequestSizeLimit(SugerenciaOficioBody.MaxBodyBytes)]
    [EnableRateLimiting(MarketRateLimits.AssistantAiPolicy)]
    [ProducesResponseType<SugerenciaOficioResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, _problemJson)]
    public async Task<IActionResult> Suggest([FromBody] SugerenciaOficioBody body, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "private, no-store";
        if (await service.SugerirAsync(User.FindFirst("sub")?.Value ?? string.Empty, body, cancellationToken) is { } response)
        {
            return Ok(response);
        }

        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, StatusCodes.Status404NotFound, ReasonPhrases.GetReasonPhrase(StatusCodes.Status404NotFound));
        problem.Extensions["code"] = "photo_not_found";
        return new ObjectResult(problem) { StatusCode = StatusCodes.Status404NotFound, ContentTypes = { _problemJson } };
    }
}
