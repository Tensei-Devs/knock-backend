using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Knock.TestKit;

/// <summary>
/// Spec 065: llaves y tokens de App Check de prueba (generados en cada ejecución) y un servidor de llaves simulado. Ninguna prueba llama a Google.
/// </summary>
internal sealed class AppCheckTestKey : IDisposable
{
    public const string ProjectNumber = "000000000001";
    public const string AppId = "1:000000000001:android:aaaaaaaaaaaaaaaa";
    public const string Issuer = "https://firebaseappcheck.googleapis.com/" + ProjectNumber;
    public const string Audience = "projects/" + ProjectNumber;

    private readonly RSA _rsa = RSA.Create(2048);

    public AppCheckTestKey(string kid = "llave-de-prueba") => Kid = kid;

    public string Kid { get; }

    public string Jwks
    {
        get
        {
            var parameters = _rsa.ExportParameters(false);
            var key = new
            {
                kty = "RSA",
                use = "sig",
                alg = "RS256",
                kid = Kid,
                n = Base64UrlEncoder.Encode(parameters.Modulus),
                e = Base64UrlEncoder.Encode(parameters.Exponent),
            };
            return JsonSerializer.Serialize(new { keys = new[] { key } });
        }
    }

    public string Issue(
        string issuer = Issuer,
        string audience = Audience,
        string? subject = AppId,
        DateTime? expires = null,
        string algorithm = SecurityAlgorithms.RsaSha256,
        string type = "JWT",
        string? kid = null)
    {
        var end = expires ?? DateTime.UtcNow.AddHours(1);
        var claims = new Dictionary<string, object> { ["aud"] = new[] { audience, "projects/knock-ficticio" } };
        if (subject is not null)
        {
            claims["sub"] = subject;
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Claims = claims,
            IssuedAt = end.AddHours(-2),
            NotBefore = end.AddHours(-2),
            Expires = end,
            TokenType = type,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(_rsa) { KeyId = kid ?? Kid }, algorithm),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    /// <summary>Token firmado con HMAC (algoritmo distinto de RS256) que dice usar el mismo <c>kid</c>.</summary>
    public string IssueHmac() => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = Issuer,
        Audience = Audience,
        Claims = new Dictionary<string, object> { ["sub"] = AppId },
        Expires = DateTime.UtcNow.AddHours(1),
        TokenType = "JWT",
        SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)) { KeyId = Kid }, SecurityAlgorithms.HmacSha256),
    });

    /// <summary>Token sin firma (<c>alg: none</c>).</summary>
    public string IssueUnsigned() =>
        Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes($$"""{"alg":"none","typ":"JWT","kid":"{{Kid}}"}"""))
        + "." + Base64UrlEncoder.Encode(Encoding.UTF8.GetBytes($$"""{"iss":"{{Issuer}}","aud":"{{Audience}}","sub":"{{AppId}}","exp":4102444800}""")) + ".";

    public void Dispose() => _rsa.Dispose();
}

/// <summary>Servidor de llaves simulado: cuenta las descargas y puede caerse o no contestar nunca.</summary>
internal sealed class FakeJwksHandler(string jwks) : HttpMessageHandler
{
    private int _requests;

    public int Requests => Volatile.Read(ref _requests);

    public ConcurrentQueue<Uri> Urls { get; } = new();

    public bool Down { get; init; }

    public bool Hangs { get; init; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _requests);
        Urls.Enqueue(request.RequestUri!);
        if (Hangs)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        return Down
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(jwks, Encoding.UTF8, "application/json") };
    }
}
