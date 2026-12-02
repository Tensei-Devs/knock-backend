using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using Knock.SecurityTest.Support;
using MongoDB.Bson;
using Xunit;

namespace Knock.SecurityTest.Market;

/// <summary>Spec 061, enmienda del 2026-12-01 (OPI-01, CA-E02): el detalle de una opinión del panel no responde sin token del panel ni con el token de la app. Mercado real con la puerta de permisos que falla cerrado.</summary>
public sealed class Spec061DetalleOpinionSeguridadTests
{
    [Fact]
    public async Task Sin_Token_O_Con_Token_De_La_App_Responde_401_CA_061_E02()
    {
        using var factory = await SecurityMarketFactory.CreateAsync();
        using var client = factory.CreateClient();
        var path = $"/api/v1/admin/opiniones/{ObjectId.GenerateNewId()}";

        using var anonymous = await client.GetAsync(new Uri(path, UriKind.Relative));
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TokenForge.Valid());
        using var appToken = await client.SendAsync(request);

        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        appToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
