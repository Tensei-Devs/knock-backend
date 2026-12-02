namespace Knock.Identity.Api.Modules.Account.Services;

/// <summary>
/// Borrado de la cuenta de la persona en Firebase Authentication (spec 039, enmienda «borrado en Firebase Authentication», FIR-01 a FIR-05). Identidad lo llama dentro de <c>VerificarEliminaciones</c> ANTES de borrar el celular
/// cifrado, que se conserva mientras la cuenta está <c>eliminando</c>. Devuelve <see langword="true"/> solo si Firebase confirmó que el usuario ya no existe; un fallo se lanza o devuelve <see langword="false"/> y la tarea lo reintenta.
/// </summary>
internal interface IFirebaseAccountEraser
{
    Task<bool> EraseAsync(string sub, CancellationToken cancellationToken);
}

/// <summary>Valor por omisión mientras no exista el borrado en Firebase: no hay nada que borrar fuera de Knock, así que el paso se da por cumplido. La implementación real sustituye este registro.</summary>
internal sealed class NoFirebaseAccountEraser : IFirebaseAccountEraser
{
    public Task<bool> EraseAsync(string sub, CancellationToken cancellationToken) => Task.FromResult(true);
}
