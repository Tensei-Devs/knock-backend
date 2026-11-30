using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Knock.Gateway.Hosting.AppCheck;

/// <summary>Resultados contados (spec 065, R-05 y §7.1): cada petición evaluada tiene exactamente uno.</summary>
internal static class AppCheckResult
{
    public const string Valid = "valido";
    public const string Missing = "ausente";
    public const string Invalid = "invalido";
    public const string Expired = "vencido";
    public const string AppNotAllowed = "app_no_permitida";
    public const string NoVerifier = "sin_verificador";
}

/// <summary>
/// Clasifica el encabezado <c>X-Firebase-AppCheck</c> (spec 065, R-04 y R-05) con las llaves en memoria; nunca descarga nada. El orden es: forma,
/// firma y reclamos (<c>invalido</c>), vencimiento (<c>vencido</c>) y app (<c>app_no_permitida</c>). No guarda ni registra el token.
/// </summary>
internal sealed class AppCheckVerifier(AppCheckSettings settings, AppCheckKeys keys, TimeProvider clock)
{
    /// <summary>Un encabezado más largo se cuenta como inválido sin leerlo (R-09).</summary>
    private const int _maximumLength = 4 * 1024;

    private readonly JsonWebTokenHandler _handler = new();

    public async Task<string> ClassifyAsync(StringValues header)
    {
        if (header.Count == 0)
        {
            return AppCheckResult.Missing;
        }

        if (header.Count > 1 || header[0] is not { Length: > 0 and <= _maximumLength } raw || !_handler.CanReadToken(raw))
        {
            return AppCheckResult.Invalid;
        }

        var unverified = _handler.ReadJsonWebToken(raw);
        if (unverified.Alg != SecurityAlgorithms.RsaSha256 || unverified.Typ != "JWT" || string.IsNullOrEmpty(unverified.Kid) || unverified.ValidTo == DateTime.MinValue)
        {
            return AppCheckResult.Invalid;
        }

        if (!keys.HasKeys)
        {
            return AppCheckResult.NoVerifier;
        }

        if (keys.Find(unverified.Kid) is not { } key)
        {
            keys.RequestRenewal();
            return AppCheckResult.Invalid;
        }

        // La hora se lee fuera de la biblioteca: si el reloj falla, la excepción sale y la petición se cuenta como sin_verificador.
        var validation = await _handler.ValidateTokenAsync(raw, Parameters(key, clock.GetUtcNow().UtcDateTime));
        // La biblioteca comprueba primero la firma: «vencido» solo se dice de un token firmado con una llave publicada.
        if (validation.Exception is SecurityTokenInvalidLifetimeException)
        {
            return AppCheckResult.Expired;
        }

        if (!validation.IsValid || validation.SecurityToken is not JsonWebToken token || string.IsNullOrEmpty(token.Subject))
        {
            return AppCheckResult.Invalid;
        }

        return settings.AllowedApps.Contains(token.Subject, StringComparer.Ordinal) ? AppCheckResult.Valid : AppCheckResult.AppNotAllowed;
    }

    private TokenValidationParameters Parameters(SecurityKey key, DateTime now) => new()
    {
        ValidateIssuer = true,
        ValidIssuer = $"https://firebaseappcheck.googleapis.com/{settings.ProjectNumber}",
        ValidateAudience = true,
        ValidAudience = $"projects/{settings.ProjectNumber}",
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = key,
        RequireSignedTokens = true,
        RequireExpirationTime = true,
        ValidateLifetime = true,
        // Vigencia contra el reloj inyectado y sin tolerancia; R-04 solo pide «exp» vigente.
        LifetimeValidator = (_, expires, _, _) => expires > now,
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        ValidTypes = ["JWT"],
        LogValidationExceptions = false,
    };
}
