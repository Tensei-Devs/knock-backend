using System.Net;
using System.Text;
using AwesomeAssertions;
using Knock.SecurityTest.Support;

namespace Knock.SecurityTest.Assistant;

/// <summary>
/// Spec 067 (CA-09, CA-10): seguridad negativa de <c>POST /api/v1/asistente/sugerencia-oficio</c> en Mercado real en Production, con la función apagada (estado por omisión): nada llama a Azure.
/// Solo datos ficticios.
/// </summary>
public sealed class Spec067SeguridadTests
{
    private const string _route = "/api/v1/asistente/sugerencia-oficio";
    private const string _marker = "texto secreto zq7";

    /// <summary>La ruta construye el módulo de archivos: se le da un almacenamiento local que nunca se llega a usar.</summary>
    private static Task<SecurityMarketFactory> CrearAsync() =>
        SecurityMarketFactory.CreateAsync(new Dictionary<string, string?> { ["ConnectionStrings:KnockBlob"] = "UseDevelopmentStorage=true" });

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string? token, string json)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_route, UriKind.Relative)) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (token is not null)
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request);
    }

    [Theory]
    [InlineData("""{"texto":"corto"}""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("{}", HttpStatusCode.UnprocessableEntity)]
    [InlineData("""{"archivoId":"zq7","consentimientoAnalisisFoto":true}""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("""{"archivoId":"0123456789abcdef0123456789abcdef","texto":"texto secreto zq7"}""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("""{"texto":"texto secreto zq7""", HttpStatusCode.BadRequest)]
    public async Task Entradas_Invalidas_No_Repiten_El_Contenido_CA_067_09_CA_067_10(string json, HttpStatusCode expected)
    {
        await using var factory = await CrearAsync();
        using var client = factory.CreateClient();

        using var response = await PostAsync(client, TokenForge.Valid(Guid.NewGuid().ToString("D")), json);

        await SecureHttp.AssertProblemAsync(response, expected, "zq7", "0123456789abcdef0123456789abcdef");
    }

    [Fact]
    public async Task Sin_Token_Cuerpo_Grande_Y_Limite_CA_067_09()
    {
        await using var factory = await CrearAsync();
        using var client = factory.CreateClient();
        var token = TokenForge.Valid(Guid.NewGuid().ToString("D"));
        var valid = $$"""{"texto":"{{_marker}}"}""";

        using var anonymous = await PostAsync(client, null, valid);
        using var large = await PostAsync(client, token, $$"""{"texto":"{{new string('a', 5000)}}"}""");
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
        {
            using var response = await PostAsync(client, token, valid);
            statuses.Add(response.StatusCode);
        }

        await SecureHttp.AssertProblemAsync(anonymous, HttpStatusCode.Unauthorized, _marker);
        large.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        statuses.Should().Contain(HttpStatusCode.TooManyRequests, "asistente-ia permite 10 por minuto por persona");
        statuses[0].Should().Be(HttpStatusCode.OK);
    }
}
