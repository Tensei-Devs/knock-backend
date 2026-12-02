namespace Knock.Messaging.Api.Modules.Avisos;

/// <summary>Contrato del módulo Avisos para los demás módulos de Mensajería: lo que se borra y se verifica de una persona eliminada (spec 037, PRE-03; spec 039, ELI-02).</summary>
internal interface IAvisosApi
{
    /// <summary>Borra los dispositivos, los avisos y las preferencias de la persona. Idempotente.</summary>
    Task ErasePersonAsync(string person, CancellationToken cancellationToken);

    /// <summary>Si todavía queda algún dispositivo, aviso o preferencia de la persona.</summary>
    Task<bool> HasPersonDataAsync(string person, CancellationToken cancellationToken);
}
