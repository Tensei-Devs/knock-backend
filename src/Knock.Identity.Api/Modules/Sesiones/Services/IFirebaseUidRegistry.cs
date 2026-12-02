namespace Knock.Identity.Api.Modules.Sesiones.Services;

/// <summary>
/// Guarda los UID de Firebase de la cuenta (spec 039, enmiendas «UID exacto» y «umbral de UID»): cada ID token que Identidad verifica deja su UID en la cuenta para poder borrar ese usuario de Firebase al eliminarla. Lo implementa
/// el módulo Account; el inicio de sesión solo lo llama. Ningún registro ni evento lleva el UID.
/// </summary>
internal interface IFirebaseUidRegistry
{
    /// <param name="userId"><c>_id</c> de la cuenta (24 dígitos hexadecimales).</param>
    /// <param name="sub">Identificador público de la cuenta, solo para los registros.</param>
    /// <param name="uid">UID de Firebase del token ya verificado.</param>
    /// <param name="cancellationToken">Cancelación de la petición.</param>
    Task RememberAsync(string userId, string sub, string uid, CancellationToken cancellationToken);
}
