namespace Knock.Messaging.Api.Modules.Avisos;

/// <summary>Contrato del módulo Avisos para los demás módulos de Mensajería: lo que se borra y se verifica de una persona eliminada (spec 037, PRE-03; spec 039, ELI-02).</summary>
internal interface IAvisosApi
{
    /// <summary>Borra los dispositivos, los avisos y las preferencias de la persona. Idempotente.</summary>
    Task ErasePersonAsync(string person, CancellationToken cancellationToken);

    /// <summary>Si todavía queda algún dispositivo, aviso o preferencia de la persona.</summary>
    Task<bool> HasPersonDataAsync(string person, CancellationToken cancellationToken);

    /// <summary>
    /// Avisa con texto fijo y sin nombre a la contraparte de una persona que dejó de estar disponible (spec 039, ELI-04): <c>tecnico_no_disponible</c> si <paramref name="personWasTechnician"/>, si no
    /// <c>cuenta_no_disponible</c>. <paramref name="eventId"/> hace idempotente el aviso por destinatario.
    /// </summary>
    Task NotifyUnavailableAsync(string eventId, string recipient, string recipientRole, string resource, bool personWasTechnician, CancellationToken cancellationToken);
}

/// <summary>Lo que el módulo Avisos guarda de una persona y puede borrar y consultar (spec 037, PRE-03): dispositivos, avisos y preferencias.</summary>
internal interface IAvisosDePersona
{
    Task ErasePersonAsync(string person, CancellationToken cancellationToken);

    Task<bool> HasPersonDataAsync(string person, CancellationToken cancellationToken);
}
