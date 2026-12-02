using Asp.Versioning;
using Knock.Identity.Api.Hosting;
using Knock.Identity.Api.Modules.Usuarios.Services;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Identity.Api.Modules.Usuarios.Controllers.V1;

/// <summary>
/// Entrega interna de <c>TecnicoEliminado</c> de Mercado (spec 046, PRO-D01): solo la llama Mercado con su token de servicio y el permiso <c>tecnico-eliminado</c> (<see cref="InternalServiceTokenAttribute"/>);
/// el gateway no la enruta. Deja la cuenta como no técnica y responde 202, también si ya lo estaba. Nunca se cachea.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/interno/tecnicos-eliminados")]
[InternalServiceToken(Permission)]
internal sealed class InternalTechnicianDeletedController(TechnicianDeletedConsumer consumer) : InternalEventDeliveryController<TechnicianDeletedEventBody>
{
    public const string Permission = "tecnico-eliminado";

    protected override Task ConsumeAsync(TechnicianDeletedEventBody body, CancellationToken cancellationToken) => consumer.ConsumeAsync(body, cancellationToken);
}
