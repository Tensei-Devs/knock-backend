using Asp.Versioning;
using Knock.Identity.Api.Hosting;
using Knock.Identity.Api.Modules.Usuarios.Services;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Identity.Api.Modules.Usuarios.Controllers.V1;

/// <summary>
/// Entrega interna de <c>TecnicoRegistrado</c> de Mercado (spec 046, R-39): solo la llama Mercado con su token de servicio y el permiso <c>tecnico-registrado</c> (<see cref="InternalServiceTokenAttribute"/>);
/// el gateway no la enruta. Marca la cuenta como técnica y responde 202, también si ya lo estaba. Nunca se cachea.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/interno/tecnicos-registrados")]
[InternalServiceToken(Permission)]
internal sealed class InternalTechnicianRegisteredController(TechnicianRegisteredConsumer consumer) : InternalEventDeliveryController<TechnicianRegisteredEventBody>
{
    public const string Permission = "tecnico-registrado";

    protected override Task ConsumeAsync(TechnicianRegisteredEventBody body, CancellationToken cancellationToken) => consumer.ConsumeAsync(body, cancellationToken);
}
