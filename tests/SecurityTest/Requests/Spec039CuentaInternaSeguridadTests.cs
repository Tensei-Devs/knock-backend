extern alias MarketApi;

using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Modules.Requests.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Knock.SecurityTest.Requests;

/// <summary>
/// Spec 039, enmienda 2026-11-26 (CA-E01): las tres rutas internas de la cuenta en Mercado rechazan a quien no trae el permiso <c>cuenta</c> o el <c>usuarioId</c> de la ruta.
/// MongoDB y Redis apuntan a destinos que no responden: un rechazo con 401 o 403 solo es posible si la petición no leyó ni cambió datos. No necesita contenedores.
/// </summary>
public sealed class Spec039CuentaInternaSeguridadTests
{
    public static TheoryData<string, string> Routes { get; } = new()
    {
        { "GET", "pendientes" },
        { "POST", "cancelaciones" },
        { "POST", "eliminada" },
        { "GET", "eliminacion/verificacion" },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Sin_Permiso_O_Con_Otra_Persona_Responde_403_Y_Sin_Token_Valido_401_CA_039_E01(string method, string action)
    {
        using var factory = new UnreachableMarket();
        using var client = factory.CreateClient();
        var person = Guid.NewGuid().ToString("D");
        var path = new Uri($"/api/v1/interno/cuentas/{person}/{action}", UriKind.Relative);

        async Task<HttpStatusCode> SendAsync(string? token)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        }

        static string Token(string subject, string permission, byte[]? key = null) =>
            InternalServiceTokens.Issue(subject, "sin-elemento", [permission], key: key);

        (await SendAsync(null)).Should().Be(HttpStatusCode.Unauthorized);
        (await SendAsync(Token(person, "cuenta", RandomNumberGenerator.GetBytes(32)))).Should().Be(HttpStatusCode.Unauthorized, "una clave ajena no firma como Identidad");
        (await SendAsync(Token(person, "historial"))).Should().Be(HttpStatusCode.Forbidden, "el token no trae el permiso cuenta");
        (await SendAsync(Token(Guid.NewGuid().ToString("D"), "cuenta"))).Should().Be(HttpStatusCode.Forbidden, "el token es de otra persona");

        // Control: con el token correcto la petición sí pasa la autorización y falla al buscar la base, que no existe.
        var allowed = await SendAsync(Token(person, "cuenta"));
        ((int)allowed).Should().BeGreaterThanOrEqualTo(500);
    }

    private sealed class UnreachableMarket : WebApplicationFactory<RequestsApi>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            var values = new Dictionary<string, string?>
            {
                ["ConnectionStrings:KnockMongo"] = "mongodb://127.0.0.1:9/?directConnection=true&serverSelectionTimeoutMS=500&connectTimeoutMS=500",
                ["ConnectionStrings:KnockRedis"] = "127.0.0.1:9,connectTimeout=500,password=" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
                ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                ["Busqueda:Cursor:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                ["Security:InternalTokens:IdentityKey"] = InternalServiceTokens.KeyBase64,
            };
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(values));
        }
    }
}
