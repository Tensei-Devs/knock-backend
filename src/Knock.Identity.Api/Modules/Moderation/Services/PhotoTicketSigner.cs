using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Knock.Identity.Api.Modules.Moderation.Dtos;
using Knock.Identity.Api.Modules.Sesiones.Services;

namespace Knock.Identity.Api.Modules.Moderation.Services;

/// <summary>Resultado de revisar el enlace de una foto: la firma se revisa antes que el vencimiento para no revelar nada a quien la altera.</summary>
internal enum PhotoTicketCheck
{
    Valid,
    Invalid,
    Expired,
}

/// <summary>
/// Enlace de corta vida a una foto de verificación (spec 053, R-17 y enmienda VER-06). SEGURIDAD: no guarda nada; el enlace es una ruta del propio servicio con un vencimiento y una firma
/// HMAC-SHA256 que cubre la persona del panel, la verificación, el tipo de foto y el vencimiento, así que no sirve a otra persona, otra foto ni más tiempo. Sigue exigiendo el token del
/// panel, el permiso y el doble factor: la firma solo acota el tiempo y el destino. Usa la llave HMAC de la spec 009 con un prefijo propio para separar su uso.
/// </summary>
internal sealed class PhotoTicketSigner(PhoneProtectionKeys keys, TimeProvider clock)
{
    /// <summary>Los enlaces duran 5 minutos (R-17, D-04).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private const string _purpose = "panel-foto-v1";

    public VerificationPhotoLink Issue(string sub, string verificationId, string photoType)
    {
        var expires = clock.GetUtcNow().Add(Lifetime);
        var seconds = expires.ToUnixTimeSeconds();
        var url = $"/api/v1/admin/verificaciones/{verificationId}/fotos/{photoType}?vence={seconds.ToString(CultureInfo.InvariantCulture)}&firma={Sign(sub, verificationId, photoType, seconds)}";
        return new VerificationPhotoLink(photoType, url, expires.UtcDateTime);
    }

    public PhotoTicketCheck Check(string sub, string verificationId, string photoType, long expires, string signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        var expected = Encoding.ASCII.GetBytes(Sign(sub, verificationId, photoType, expires));
        var given = Encoding.ASCII.GetBytes(signature.ToUpperInvariant());
        if (!CryptographicOperations.FixedTimeEquals(expected, given))
        {
            return PhotoTicketCheck.Invalid;
        }

        return clock.GetUtcNow().ToUnixTimeSeconds() > expires ? PhotoTicketCheck.Expired : PhotoTicketCheck.Valid;
    }

    private string Sign(string sub, string verificationId, string photoType, long expires)
    {
        var message = string.Join('|', _purpose, sub, verificationId, photoType, expires.ToString(CultureInfo.InvariantCulture));
        return Convert.ToHexString(HMACSHA256.HashData(keys.CurrentHmacKey, Encoding.UTF8.GetBytes(message)));
    }
}
