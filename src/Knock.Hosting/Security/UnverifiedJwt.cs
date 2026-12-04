using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Knock.Hosting.Security;

/// <summary>
/// Lee un JWT sin validarlo (destinatario, <c>sid</c> o encabezado). <c>CanReadToken</c> solo cuenta segmentos: un texto como <c>a.b.c</c> lo pasa y al leerlo
/// lanza, lo que respondía 500. Aquí un texto ilegible es <see langword="null"/>; validarlo sigue siendo cosa de la autenticación.
/// </summary>
public static class UnverifiedJwt
{
    public static JsonWebToken? TryRead(string token)
    {
        var handler = new JsonWebTokenHandler();
        if (!handler.CanReadToken(token))
        {
            return null;
        }

        try
        {
            return handler.ReadJsonWebToken(token);
        }
        catch (Exception exception) when (exception is ArgumentException or SecurityTokenException)
        {
            return null;
        }
    }
}
