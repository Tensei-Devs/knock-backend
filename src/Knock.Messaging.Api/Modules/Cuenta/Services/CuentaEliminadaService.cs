using Knock.Contracts.Accounts;
using Knock.Messaging.Api.Modules.Avisos;
using Knock.Messaging.Api.Modules.Conversaciones;

namespace Knock.Messaging.Api.Modules.Cuenta.Services;

/// <summary>
/// Lo que Mensajería hace cuando Identidad le avisa de <c>CuentaEliminada</c> (spec 039, ELI-02; spec 037, PRE-03; spec 030, ELI-C01): cerrar las conversaciones de la persona en solo lectura y avisar a la otra
/// parte, borrar los dispositivos, los avisos y las preferencias de la persona y responder la verificación. El aviso a la otra parte usa el mismo <c>eventoId</c> que el de Mercado
/// (<see cref="AvisoNoDisponible.EventId"/>, un resumen opaco de la pareja), así que quien lo recibe de las dos fuentes lo ve una sola vez. Cada paso es idempotente: repetir el evento no cambia nada.
/// </summary>
internal sealed class CuentaEliminadaService(IAvisosApi notices, IConversacionesApi conversations, TimeProvider clock)
{
    public async Task EraseAsync(string person, CancellationToken cancellationToken)
    {
        await CloseConversationsAsync(person, onlyAsTechnician: false, cancellationToken);
        await notices.ErasePersonAsync(person, cancellationToken);
    }

    /// <summary>
    /// Cierra las conversaciones de <paramref name="person"/> (solo las de técnico si <paramref name="onlyAsTechnician"/>) y avisa a la otra parte con texto fijo: <c>tecnico_no_disponible</c> si quien se va era el
    /// técnico, <c>cuenta_no_disponible</c> si era el cliente (spec 039, ELI-04).
    /// </summary>
    public async Task CloseConversationsAsync(string person, bool onlyAsTechnician, CancellationToken cancellationToken)
    {
        var closed = await conversations.CloseForDeletionAsync(person, onlyAsTechnician, clock.GetUtcNow().UtcDateTime, cancellationToken);
        foreach (var conversation in closed)
        {
            await notices.NotifyUnavailableAsync(
                NoticeId(person, conversation.ContraparteId), conversation.ContraparteId, conversation.ContraparteRol, conversation.ConversacionId, conversation.PersonaEraTecnico, cancellationToken);
        }
    }

    public async Task<VerificacionDeEliminacion> VerifyAsync(string person, CancellationToken cancellationToken) =>
        new(await notices.HasPersonDataAsync(person, cancellationToken) || await conversations.HasOpenForPersonAsync(person, cancellationToken));

    /// <summary>El <c>eventoId</c> del aviso de <paramref name="person"/> a su contraparte <paramref name="counterpart"/>: el mismo en Mercado y Mensajería para que no se duplique.</summary>
    public static string NoticeId(string person, string counterpart) => AvisoNoDisponible.EventId(person, counterpart);
}
