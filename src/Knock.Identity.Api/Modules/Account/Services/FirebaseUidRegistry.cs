using System.Security.Cryptography;
using Knock.Identity.Api.Common.Crypto;
using Knock.Identity.Api.Modules.Account.Data;
using Knock.Identity.Api.Modules.Sesiones.Services;

namespace Knock.Identity.Api.Modules.Account.Services;

/// <summary>Cifrado y descifrado de los UID de Firebase de una cuenta con el cifrado de campos de Identidad (<see cref="FieldCipher"/>); el dato asociado liga cada UID a su cuenta.</summary>
internal static class FirebaseUidCrypto
{
    public static string Context(string userId) => $"usuarios|firebaseUid|{userId}";

    public static string Seal(FieldCipher cipher, string userId, string uid) => cipher.Encrypt(uid, Context(userId));

    public static string Open(FieldCipher cipher, string userId, string sealedUid) => cipher.Decrypt(sealedUid, Context(userId));
}

/// <summary>
/// Guarda los UID de Firebase de la cuenta (spec 039, UID-01 y UMB-01 a UMB-04). La lista no tiene tope duro: cinco es el umbral desde el que se consulta a Firebase y se descartan <b>solo</b> los UID que Firebase confirma que ya no
/// existen; si cada uno sigue existiendo el nuevo se guarda igual, con 20 vigentes se deja un <c>Warning</c> y se conserva cada UID, y si Firebase falla al podar no se descarta nada (la poda se reintenta en el siguiente inicio de sesión).
/// Ningún registro lleva el UID.
/// </summary>
internal sealed partial class FirebaseUidRegistry(IAccountStore store, FieldCipher cipher, IFirebaseUsers users, ILogger<FirebaseUidRegistry> logger) : IFirebaseUidRegistry
{
    /// <summary>Desde cuántos UID guardados se intenta limpiar los que ya no existen en Firebase.</summary>
    public const int PruneThreshold = 5;

    /// <summary>Cuántos UID vigentes dejan el aviso <c>firebase_uids_en_tope</c>; nunca descarta ni rechaza nada.</summary>
    public const int WarningLimit = 20;

    public async Task RememberAsync(string userId, string sub, string uid, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(userId);
        ArgumentException.ThrowIfNullOrEmpty(uid);
        var stored = new List<(string Cipher, string? Uid)>();
        foreach (var sealedUid in await store.ReadFirebaseUidsAsync(userId, cancellationToken))
        {
            stored.Add((sealedUid, TryOpen(userId, sealedUid)));
        }

        if (stored.Any(entry => string.Equals(entry.Uid, uid, StringComparison.Ordinal)))
        {
            return;
        }

        var kept = stored.Count;
        if (stored.Count >= PruneThreshold && await PruneAsync(userId, stored, cancellationToken) is { } removed)
        {
            kept -= removed;
        }

        if (kept >= WarningLimit)
        {
            LogAtLimit(logger, sub);
        }

        string newCipher;
        try
        {
            newCipher = FirebaseUidCrypto.Seal(cipher, userId, uid);
        }
        catch (InvalidOperationException)
        {
            // Sin llave de cifrado de campos no se guarda en claro: el inicio de sesión sigue y la cuenta queda como una anterior (UID-03).
            LogNotStored(logger);
            return;
        }

        await store.PushFirebaseUidAsync(userId, newCipher, cancellationToken);
    }

    /// <returns>Cuántos descartó, o <see langword="null"/> si Firebase no está disponible o falló (no se descarta nada).</returns>
    private async Task<int?> PruneAsync(string userId, List<(string Cipher, string? Uid)> stored, CancellationToken cancellationToken)
    {
        if (!users.IsConfigured)
        {
            return null;
        }

        var gone = new List<string>();
        try
        {
            foreach (var (sealedUid, uid) in stored.Where(entry => entry.Uid is not null))
            {
                if (!await users.ExistsAsync(uid!, cancellationToken))
                {
                    gone.Add(sealedUid);
                }
            }
        }
        catch (FirebaseUsersException)
        {
            // UMB-04: si la consulta falla no se descarta nada; el UID nuevo se guarda y la poda se reintenta en el siguiente inicio de sesión.
            LogPruneFailed(logger);
            return null;
        }

        await store.PullFirebaseUidsAsync(userId, gone, cancellationToken);
        return gone.Count;
    }

    private string? TryOpen(string userId, string sealedUid)
    {
        try
        {
            return FirebaseUidCrypto.Open(cipher, userId, sealedUid);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            // Un valor que no se descifra se conserva (nunca se pierde un UID por no poder leerlo) y no cuenta como repetido.
            return null;
        }
    }

    [LoggerMessage(EventId = 3930, Level = LogLevel.Warning, Message = "firebase_uids_en_tope: the account keeps every Firebase user id and has reached the safety limit; account {UserId}")]
    private static partial void LogAtLimit(ILogger logger, string userId);

    [LoggerMessage(EventId = 3932, Level = LogLevel.Warning, Message = "The Firebase user id could not be stored: the field encryption key is not configured")]
    private static partial void LogNotStored(ILogger logger);

    [LoggerMessage(EventId = 3931, Level = LogLevel.Warning, Message = "Firebase could not confirm which stored user ids still exist; nothing was discarded")]
    private static partial void LogPruneFailed(ILogger logger);
}
