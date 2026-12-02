using Knock.Identity.Api.Common.Errors;
using Knock.Identity.Api.Modules.Account.Data;
using Knock.Identity.Api.Modules.Account.Domain;
using Knock.Identity.Api.Modules.Sesiones.Services;
using Knock.Identity.Api.Modules.Trust;

namespace Knock.Identity.Api.Modules.Account.Services;

/// <summary>
/// Ejecuta la eliminación de una cuenta, la inmediata (spec 039, ELI-01) o la del vencimiento de los 7 días (R-25), con la misma secuencia: purga las fotos y llaves de verificación (spec 057), abre el registro por servicio
/// (ELI-02), borra los datos personales y cierra las sesiones (la cuenta queda <c>eliminando</c>), deja <c>CuentaEliminada</c> para Mercado y para Mensajería y programa la verificación (spec 054, TAR-01). Cada paso es idempotente: si algo
/// falla, repetirlo termina el trabajo. La eliminación no se da por completa aquí: <c>VerificarEliminaciones</c> la completa cuando los tres servicios confirman.
/// </summary>
internal sealed class AccountErasureService(
    IAccountStore store,
    ITrustApi trust,
    IAccountOutbox outbox,
    IEliminacionesStore eliminations,
    ISessionCanceller cancelled,
    IFirebaseAccountEraser firebase)
{
    /// <summary>Cada cuántos minutos corre <c>VerificarEliminaciones</c> (spec 054, TAR-01).</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

    /// <returns>Cuántas sesiones cerró, o <see langword="null"/> si la cuenta ya no cumplía la condición (cancelada, ya eliminada o gracia vigente).</returns>
    public async Task<int?> ExecuteAsync(AccountSnapshot account, bool immediate, DateTime now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);

        // Sin la cuenta de servicio de Firebase la eliminación completa no empieza: falla cerrado antes de borrar nada (spec 039, FIR-04 y CA-E11).
        if (!firebase.IsAvailable)
        {
            throw new DomainException(DomainErrorKind.ServiceUnavailable, "The Firebase user deletion is not available.", AccountErrorCodes.FirebaseUnavailable);
        }

        await trust.PurgeAccountAsync(account.Sub, cancellationToken);
        await eliminations.StartAsync(account.Sub, now, cancellationToken);
        await outbox.EnqueueDeletionCheckAsync(now + CheckInterval, cancellationToken);
        var revoked = await store.EraseAccountAsync(account.Id, now, immediate, cancellationToken);
        if (revoked is null)
        {
            await eliminations.DiscardAsync(account.Sub, cancellationToken);
            return null;
        }

        await outbox.EnqueueAccountDeletedAsync(account.Sub, "market", 1, cancellationToken);
        await outbox.EnqueueAccountDeletedAsync(account.Sub, "messaging", 1, cancellationToken);
        foreach (var sessionId in revoked)
        {
            await cancelled.CancelAsync(sessionId, SessionTokenIssuer.AccessTokenLifetime, cancellationToken);
        }

        return revoked.Count;
    }
}
