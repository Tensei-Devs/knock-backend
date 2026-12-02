using Knock.Contracts.Accounts;
using Knock.Messaging.Api.Modules.Avisos;

namespace Knock.Messaging.Api.Modules.Cuenta.Services;

/// <summary>
/// Lo que Mensajería hace cuando Identidad le avisa de <c>CuentaEliminada</c> (spec 039, ELI-02; spec 037, PRE-03): borrar los dispositivos, los avisos y las preferencias de la persona y responder la verificación.
/// Cada paso es idempotente: repetir el evento no cambia nada.
/// </summary>
internal sealed class CuentaEliminadaService(IAvisosApi notices)
{
    public Task EraseAsync(string person, CancellationToken cancellationToken) => notices.ErasePersonAsync(person, cancellationToken);

    public async Task<VerificacionDeEliminacion> VerifyAsync(string person, CancellationToken cancellationToken) =>
        new(await notices.HasPersonDataAsync(person, cancellationToken));
}
