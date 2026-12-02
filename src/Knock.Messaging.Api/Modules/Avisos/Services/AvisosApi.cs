using Knock.Messaging.Api.Modules.Avisos.Domain;
using Knock.Messaging.Api.Modules.Avisos.Push;

namespace Knock.Messaging.Api.Modules.Avisos.Services;

/// <summary>Contrato del módulo Avisos hacia los demás módulos de Mensajería (spec 037, PRE-03; spec 039, ELI-02 y ELI-04): borrar y verificar lo de una persona eliminada y avisar a su contraparte con texto fijo.</summary>
internal sealed class AvisosApi(IAvisosDePersona persons, DespachadorDeAvisos dispatcher) : IAvisosApi
{
    public Task ErasePersonAsync(string person, CancellationToken cancellationToken) => persons.ErasePersonAsync(person, cancellationToken);

    public Task<bool> HasPersonDataAsync(string person, CancellationToken cancellationToken) => persons.HasPersonDataAsync(person, cancellationToken);

    public Task NotifyUnavailableAsync(string eventId, string recipient, string recipientRole, string resource, bool personWasTechnician, CancellationToken cancellationToken) =>
        dispatcher.DispatchAsync(
            new AvisoEvent(eventId, personWasTechnician ? AvisoRules.TechnicianUnavailableEvent : AvisoRules.AccountUnavailableEvent, recipient, resource, null, recipientRole),
            cancellationToken);
}
