using System.Security.Cryptography;
using Knock.Identity.Api.Common.Crypto;
using Knock.Identity.Api.Modules.Account.Data;
using Knock.Identity.Api.Modules.Account.Domain;
using Knock.Identity.Api.Modules.Sesiones.Services;
using Knock.Identity.Api.Modules.Usuarios.Services;

namespace Knock.Identity.Api.Modules.Account.Services;

/// <summary>
/// Borrado de la cuenta de la persona en Firebase Authentication (spec 039, FIR-01 a FIR-05 y enmiendas «UID exacto» y «umbral de UID»). Identidad lo llama dentro de <c>VerificarEliminaciones</c> ANTES de borrar el celular cifrado,
/// que se conserva mientras la cuenta está <c>eliminando</c>. Devuelve <see langword="true"/> solo si Firebase confirmó cada usuario (o que ya no existe); un fallo devuelve <see langword="false"/> y la tarea lo reintenta.
/// </summary>
internal interface IFirebaseAccountEraser
{
    /// <summary>Si hay cuenta de servicio de Firebase configurada; sin ella la eliminación completa no empieza (503 <c>firebase_unavailable</c>).</summary>
    bool IsAvailable { get; }

    Task<bool> EraseAsync(AccountSnapshot account, CancellationToken cancellationToken);
}

/// <summary>
/// Borra los usuarios de Firebase de la cuenta por <b>UID exacto</b>, nunca por celular (UID-02): cada UID guardado con <c>DeleteUserAsync</c>; uno que ya no existe se da por borrado. Solo para cuentas anteriores a guardar el UID
/// (UID-03) busca por celular y borra únicamente si <c>UserIdDerivation.Derive(uid)</c> coincide con el <c>sub</c>; si no, no borra nada y deja <c>firebase_sin_coincidencia</c>. Ningún registro lleva el UID ni el celular.
/// </summary>
internal sealed partial class FirebaseAccountEraser(
    IAccountStore store,
    FieldCipher cipher,
    PhoneProtector phones,
    IFirebaseUsers users,
    ILogger<FirebaseAccountEraser> logger) : IFirebaseAccountEraser
{
    public bool IsAvailable => users.IsConfigured;

    public async Task<bool> EraseAsync(AccountSnapshot account, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (!users.IsConfigured)
        {
            return false;
        }

        try
        {
            var uids = await ReadStoredAsync(account, cancellationToken) ?? await FindLegacyAsync(account, cancellationToken);
            foreach (var uid in uids)
            {
                await users.DeleteAsync(uid, cancellationToken);
            }

            return true;
        }
        catch (FirebaseUsersException exception)
        {
            if (exception.Forbidden)
            {
                LogForbidden(logger, account.Sub);
            }
            else
            {
                LogFailed(logger);
            }

            return false;
        }
    }

    /// <returns>Los UID guardados, o <see langword="null"/> si la cuenta no tiene ninguno (cuenta anterior).</returns>
    private async Task<List<string>?> ReadStoredAsync(AccountSnapshot account, CancellationToken cancellationToken)
    {
        var sealedUids = await store.ReadFirebaseUidsAsync(account.Id, cancellationToken);
        if (sealedUids.Count == 0)
        {
            return null;
        }

        var uids = new List<string>(sealedUids.Count);
        foreach (var sealedUid in sealedUids)
        {
            try
            {
                uids.Add(FirebaseUidCrypto.Open(cipher, account.Id, sealedUid));
            }
            catch (Exception exception) when (exception is CryptographicException or FormatException)
            {
                // No se puede leer un UID guardado: no se descarta nada ni se da por borrado; queda pendiente para soporte.
                LogUnreadable(logger, account.Sub);
                throw new FirebaseUsersException("A stored Firebase user id cannot be read.", exception);
            }
        }

        return uids;
    }

    /// <summary>UID-03: sin UID guardado, busca por celular y solo acepta al usuario cuyo <c>Derive(uid)</c> es el <c>sub</c> de la cuenta; el celular cifrado todavía existe porque la cuenta está <c>eliminando</c>.</summary>
    /// <returns>El UID a borrar, o ninguno si no hay usuario o no coincide (el paso queda resuelto sin borrar nada).</returns>
    private async Task<List<string>> FindLegacyAsync(AccountSnapshot account, CancellationToken cancellationToken)
    {
        if (await store.ReadPhoneCiphertextAsync(account.Id, cancellationToken) is not { } protectedPhone)
        {
            // Sin celular ni UID no hay nada que buscar en Firebase.
            return [];
        }

        string phone;
        try
        {
            phone = phones.Unprotect(protectedPhone.Ciphertext, protectedPhone.KeyVersion, account.Id);
        }
        catch (CryptographicException exception)
        {
            LogUnreadable(logger, account.Sub);
            throw new FirebaseUsersException("The protected phone cannot be read.", exception);
        }

        var uid = await users.FindUidByPhoneAsync(phone, cancellationToken);
        if (uid is null)
        {
            return [];
        }

        if (UserIdDerivation.Derive(uid).ToString("D") != account.Sub)
        {
            LogNoMatch(logger, account.Sub);
            return [];
        }

        return [uid];
    }

    [LoggerMessage(EventId = 3940, Level = LogLevel.Warning, Message = "firebase_sin_coincidencia: the Firebase user found for the account is not its own; nothing was deleted; account {UserId}")]
    private static partial void LogNoMatch(ILogger logger, string userId);

    [LoggerMessage(EventId = 3941, Level = LogLevel.Error, Message = "firebase_forbidden: Firebase denied the permission to delete users (code 403); account {UserId}")]
    private static partial void LogForbidden(ILogger logger, string userId);

    [LoggerMessage(EventId = 3942, Level = LogLevel.Warning, Message = "Firebase user deletion failed and will be retried")]
    private static partial void LogFailed(ILogger logger);

    [LoggerMessage(EventId = 3943, Level = LogLevel.Error, Message = "firebase_uid_unreadable: a stored Firebase value cannot be read; account {UserId}")]
    private static partial void LogUnreadable(ILogger logger, string userId);
}
