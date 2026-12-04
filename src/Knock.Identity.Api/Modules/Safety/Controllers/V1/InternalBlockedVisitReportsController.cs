using Asp.Versioning;
using Knock.Identity.Api.Hosting;
using Knock.Identity.Api.Modules.Safety.Dtos;
using Knock.Identity.Api.Modules.Safety.Services;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Identity.Api.Modules.Safety.Controllers.V1;

/// <summary>
/// Entrega interna de <c>VisitaBloqueada</c> de Mercado (spec 022, enmienda 2026-12-03): solo la llama Mercado con su token de servicio y el permiso <c>visita-bloqueada</c>; el gateway no la enruta.
/// 202 si abrió el reporte o ya existía. Nunca se cachea.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/interno/reportes-visita-bloqueada")]
[InternalServiceToken(Permission)]
internal sealed class InternalBlockedVisitReportsController(BlockedVisitConsumer consumer) : InternalEventDeliveryController<BlockedVisitEventBody>
{
    public const string Permission = "visita-bloqueada";

    protected override async Task ConsumeAsync(BlockedVisitEventBody body, CancellationToken cancellationToken) => _ = await consumer.ConsumeAsync(body, cancellationToken);
}
