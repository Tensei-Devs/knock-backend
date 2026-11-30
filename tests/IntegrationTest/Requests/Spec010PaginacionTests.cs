using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using MongoDB.Bson;
using Xunit;

namespace Knock.IntegrationTest.Requests;

/// <summary>Spec 010, CA-05 (R-07): un listado con más de 50 elementos devuelve a lo más 50 y un cursor (el listado propio de solicitudes, con MongoDB real).</summary>
public sealed class Spec010PaginacionTests
{
    [Fact]
    public async Task ListWithMoreThanFiftyItems_ReturnsAtMostFiftyAndACursor_CA_010_05()
    {
        await using var host = await Spec020Host.StartAsync();
        var start = DateTime.UtcNow.AddHours(-3);
        await host.Database.GetCollection<BsonDocument>("solicitudes").InsertManyAsync(Enumerable.Range(0, 60).Select(i => new BsonDocument
        {
            { "_id", ObjectId.GenerateNewId() },
            { "clienteId", host.ClientSub },
            { "oficioClave", Spec020Host.Plumbing },
            { "oficioNombre", "Plomería" },
            { "modalidad", "domicilio" },
            { "descripcion", Spec020Host.Description },
            { "fotos", new BsonArray { Guid.CreateVersion7().ToString("N") } },
            { "dia", Spec020Host.Tomorrow() },
            { "franja", "tarde" },
            { "coloniaId", host.ColoniaId.ToString() },
            { "coloniaNombre", "Centro" },
            { "coloniaCp", "42800" },
            { "estado", "enviada" },
            { "venceEn", DateTime.UtcNow.AddHours(48) },
            { "creadoEn", start.AddMinutes(i) },
            { "actualizadoEn", start.AddMinutes(i) },
        }));

        using var first = await host.SendAsync(HttpMethod.Get, "/api/v1/solicitudes?limit=50", host.ClientSub);
        var page = await Spec020Host.ReadAsync(first);
        var cursor = page.GetProperty("nextCursor").GetString();
        using var second = await host.SendAsync(HttpMethod.Get, "/api/v1/solicitudes?limit=50&cursor=" + Uri.EscapeDataString(cursor!), host.ClientSub);
        var rest = await Spec020Host.ReadAsync(second);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        page.GetProperty("items").GetArrayLength().Should().Be(50, "a lo más 50 por página");
        cursor.Should().NotBeNullOrEmpty("quedan 10 por leer");
        rest.GetProperty("items").GetArrayLength().Should().Be(10);
        rest.GetProperty("nextCursor").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
