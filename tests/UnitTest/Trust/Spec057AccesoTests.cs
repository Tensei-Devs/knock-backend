using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using Knock.Identity.Api.Modules.Trust.Data;
using Knock.Identity.Api.Modules.Trust.Services;
using Knock.UnitTest.Identity;
using Microsoft.AspNetCore.Mvc.Routing;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Trust;

/// <summary>Spec 057, TC-HU-068-12: ninguna ruta toca la purga ni las tareas y la consulta del estado no entrega fotos, rutas ni llave. Sin MongoDB ni Blob.</summary>
public sealed class Spec057AccesoTests
{
    private static readonly string[] _forbiddenSegments = ["purga", "purge", "tarea", "task"];

    [Fact]
    public void Sin_Rutas_De_Purga_Ni_De_Tareas_En_Identidad_Ni_En_La_Puerta_TC_HU_068_12()
    {
        var identityRoutes = typeof(VerificationService).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly).Cast<MemberInfo>().Prepend(type))
            .SelectMany(member => member.GetCustomAttributes(inherit: false).OfType<IRouteTemplateProvider>())
            .Select(route => route.Template)
            .OfType<string>()
            .ToList();
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Knock.slnx")))
        {
            root = root.Parent;
        }

        using var gateway = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root!.FullName, "src", "Knock.Gateway", "appsettings.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        var gatewayRoutes = gateway.RootElement.GetProperty("ReverseProxy").GetProperty("Routes").EnumerateObject()
            .Select(route => route.Value.GetProperty("Match").GetProperty("Path").GetString()!)
            .ToList();

        identityRoutes.Should().Contain(route => route.Contains("me/verificacion", StringComparison.Ordinal), "la reflexión debe estar leyendo las rutas reales");
        foreach (var segment in _forbiddenSegments)
        {
            identityRoutes.Concat(gatewayRoutes).Should().NotContain(route => route.Contains(segment, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [InlineData("en_revision", "cifrada")]
    [InlineData("verificada", "borrada")]
    [InlineData("rechazada", "borrada")]
    [InlineData("no_verificada", "borrada")]
    public async Task El_Estado_Propio_No_Entrega_Fotos_Rutas_Ni_Llave_Antes_Ni_Despues_De_La_Purga_TC_HU_068_12(string state, string photoState)
    {
        var when = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        var latest = new StoredVerification(
            ObjectId.GenerateNewId(), "basica", state, null, null, [new StoredPhoto("ine_frente", photoState)], when, when, null, when.AddDays(7));
        var rig = Spec025ServicioTests.CreateRig(latest: latest);

        var status = await rig.Service.GetAsync("sub-1", CancellationToken.None);

        var json = JsonSerializer.SerializeToElement(status, JsonSerializerOptions.Web);
        var photo = json.GetProperty("fotos").EnumerateArray().Should().ContainSingle().Subject;
        photo.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("tipo", "estado");
        json.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo(
            "id", "nivel", "estado", "motivo", "consejos", "nivelOtorgado", "fotos", "creadoEn", "enviadoEn", "decididoEn", "expiraEn", "puedeReintentar");
        json.GetRawText().Should().NotContainEquivalentOf("http").And.NotContainEquivalentOf("llave").And.NotContainEquivalentOf("blob").And.NotContainEquivalentOf("curp");
    }
}
