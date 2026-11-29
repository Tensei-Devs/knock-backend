using Asp.Versioning;
using Knock.Hosting.Http;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Assistant.Dtos;
using Knock.Market.Api.Modules.Assistant.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Knock.Market.Api.Modules.Assistant.Controllers.V1;

/// <summary>Suggests an active trade from a private, owned photo or text (spec 067).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/asistente/sugerencia-oficio")]
[Authorize]
[PrivateNoStore(Order = int.MinValue)]
internal sealed class OficioSugerenciaController(OficioSugerenciaService service) : ControllerBase
{
    private const string _problemJson = "application/problem+json";

    [HttpPost]
    [RequestSizeLimit(OficioSugerenciaBody.MaxBodyBytes)]
    [EnableRateLimiting(MarketRateLimits.AssistantAiPolicy)]
    [ProducesResponseType<OficioSugerenciaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, _problemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, _problemJson)]
    public async Task<IActionResult> Suggest([FromBody] OficioSugerenciaBody body, CancellationToken cancellationToken)
    {
        var result = await service.SuggestAsync(User.FindFirst("sub")?.Value ?? string.Empty, body, cancellationToken);
        if (result is null)
        {
            await ProblemResponses.WriteAsync(HttpContext, StatusCodes.Status404NotFound, "Not Found", "photo_not_found");
            return new EmptyResult();
        }

        return Ok(result);
    }
}
