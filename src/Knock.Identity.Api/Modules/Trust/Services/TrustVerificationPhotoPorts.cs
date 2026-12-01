using System.Security.Cryptography;
using Knock.Identity.Api.Common.Errors;
using Knock.Identity.Api.Modules.Moderation.Dtos;
using Knock.Identity.Api.Modules.Moderation.Services;
using Knock.Identity.Api.Modules.Trust.Crypto;
using Knock.Identity.Api.Modules.Trust.Domain;
using MongoDB.Bson;

namespace Knock.Identity.Api.Modules.Trust.Services;

/// <summary>La llave de datos envuelta de una verificación (spec 025). Es <see langword="null"/> cuando ya se destruyó al decidir (spec 053, VER-05).</summary>
internal interface IWrappedKeyLookup
{
    Task<WrappedVerificationKey?> FindWrappedKeyAsync(ObjectId id, CancellationToken cancellationToken);
}

/// <summary>
/// Implementación real de <see cref="IVerificationPhotoReader"/> del panel (spec 053, VER-06) sobre <see cref="FotoVerificacionStore"/> (spec 025, T-04). SEGURIDAD Y CRIPTOGRAFÍA: el blob definitivo
/// está cifrado con la llave de la verificación; aquí se desenvuelve la llave con Key Vault, se descifra EN MEMORIA y se devuelve el contenido. Nada se escribe en disco, en caché ni en registros, y
/// ningún error repite nombres de blob, llaves ni contenido. Con la llave destruida o sin archivo no hay foto (<see langword="null"/>).
/// </summary>
internal sealed class TrustVerificationPhotoReader(FotoVerificacionStore photos, IWrappedKeyLookup keys) : IVerificationPhotoReader
{
    public async Task<VerificationPhotoContent?> ReadAsync(string verificationId, string photoType, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(verificationId, out var id) || await keys.FindWrappedKeyAsync(id, cancellationToken) is not { } wrapped)
        {
            return null;
        }

        try
        {
            var content = await photos.ReadDecryptedAsync(id, photoType, wrapped, cancellationToken);
            return content is null ? null : new VerificationPhotoContent(content, FotoVerificacionStore.ContentTypeOf(content));
        }
        catch (CryptographicException)
        {
            throw new DomainException(DomainErrorKind.ServiceUnavailable, "The photo could not be read.", VerificationErrors.StorageUnavailableCode);
        }
    }
}

/// <summary>Implementación real de <see cref="IVerificationBlobPurger"/> (spec 057): borra cuarentena y definitivo de los tres tipos de foto; idempotente.</summary>
internal sealed class TrustVerificationBlobPurger(FotoVerificacionStore photos) : IVerificationBlobPurger
{
    private static readonly string[] _allTypes = [PhotoTypes.IdFront, PhotoTypes.IdBack, PhotoTypes.Selfie];

    public Task PurgeBlobsAsync(string verificationId, CancellationToken cancellationToken) =>
        ObjectId.TryParse(verificationId, out var id) ? photos.PurgeAsync(id, _allTypes, cancellationToken) : Task.CompletedTask;
}
