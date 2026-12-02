using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Requests;

/// <summary>Spec 050, T-02: agenda del técnico (VIS-02) sobre MongoDB real; solo datos ficticios. Las corre el CI.</summary>
public sealed class Spec050AgendaTests
{
    [Fact]
    public async Task Tecnico_Ve_Su_Agenda_Con_200_Y_Sin_Datos_Del_Cliente_CA_050_01()
    {
        await using var host = await Spec050Host.StartAsync();
        var visit = await host.ConfirmedVisitAsync();

        using var response = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda", visit.Technician.Sub);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var raw = await response.Content.ReadAsStringAsync();
        var item = JsonElement.Parse(raw).GetProperty("items").EnumerateArray().Single();
        item.GetProperty("id").GetString().Should().Be(visit.VisitId.ToString());
        item.GetProperty("estado").GetString().Should().Be("confirmada");
        item.GetProperty("modalidad").GetString().Should().NotBeNullOrEmpty();
        item.GetProperty("dia").GetString().Should().Be((await host.VisitDocAsync(visit.VisitId))["dia"].AsString);
        item.GetProperty("hora").GetString().Should().NotBeNullOrEmpty();
        item.TryGetProperty("fechaHora", out _).Should().BeTrue();
        Spec020Host.CarriesValue(raw, host.ClientSub).Should().BeFalse("la agenda no lleva datos del cliente");
        Spec020Host.CarriesVisitCode(raw, visit.Code!).Should().BeFalse("la agenda no lleva el código de la visita");
        raw.Should().NotContain("Calle Ficticia");
    }

    [Fact]
    public async Task Agenda_Sin_Token_Responde_401_CA_050_02()
    {
        await using var host = await Spec050Host.StartAsync();

        using var response = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Agenda_De_Quien_No_Es_Tecnico_Responde_403_CA_050_03()
    {
        await using var host = await Spec050Host.StartAsync();
        await host.ConfirmedVisitAsync();

        using var response = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda", host.ClientSub);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Spec050Host.CodeOfAsync(response)).Should().Be("not_a_technician");
    }

    [Fact]
    public async Task Agenda_Pagina_De_20_Con_Cursor_Y_Limite_Mayor_A_50_Responde_422_CA_050_05()
    {
        await using var host = await Spec050Host.StartAsync();
        var visit = await host.ConfirmedVisitAsync();
        var template = await host.VisitDocAsync(visit.VisitId);
        var visits = host.Database.GetCollection<BsonDocument>("visitas");
        for (var i = 0; i < 20; i++)
        {
            var copy = template.DeepClone().AsBsonDocument;
            copy["_id"] = ObjectId.GenerateNewId();
            copy["solicitudId"] = ObjectId.GenerateNewId();
            await visits.InsertOneAsync(copy);
        }

        using var first = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda", visit.Technician.Sub);
        var firstPage = await Spec020Host.ReadAsync(first);
        var cursor = firstPage.GetProperty("nextCursor").GetString();
        using var second = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda?cursor=" + Uri.EscapeDataString(cursor!), visit.Technician.Sub);
        var secondPage = await Spec020Host.ReadAsync(second);
        using var tooMany = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda?limite=51", visit.Technician.Sub);

        firstPage.GetProperty("items").GetArrayLength().Should().Be(20, "por omisión la página es de 20");
        cursor.Should().NotBeNullOrEmpty();
        secondPage.GetProperty("items").GetArrayLength().Should().Be(1);
        (!secondPage.TryGetProperty("nextCursor", out var next) || next.ValueKind == JsonValueKind.Null).Should().BeTrue("es la última página");
        var ids = firstPage.GetProperty("items").EnumerateArray().Concat(secondPage.GetProperty("items").EnumerateArray()).Select(i => i.GetProperty("id").GetString());
        ids.Should().OnlyHaveUniqueItems().And.HaveCount(21);
        tooMany.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Spec020Host.ReadAsync(tooMany)).GetProperty("errors").GetProperty("limite").GetArrayLength().Should().BeGreaterThan(0);
    }

    private const double _centerLat = 20.6123;
    private const double _centerLng = -100.4045;

    private static async Task SetCenterAsync(Spec020Host host) =>
        await host.Database.GetCollection<BsonDocument>("colonias").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", host.ColoniaId),
            Builders<BsonDocument>.Update.Set("centro", new BsonDocument { { "type", "Point" }, { "coordinates", new BsonArray { _centerLng, _centerLat } } }));

    [Fact]
    public async Task Agenda_Trae_La_Zona_Igual_Al_Centro_De_La_Colonia_CA_050_E01()
    {
        await using var host = await Spec050Host.StartAsync();
        await SetCenterAsync(host);
        var visit = await host.ConfirmedVisitAsync();

        using var response = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda", visit.Technician.Sub);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var zone = (await Spec020Host.ReadAsync(response)).GetProperty("items").EnumerateArray().Single().GetProperty("zona");
        zone.GetProperty("lat").GetDouble().Should().Be(_centerLat);
        zone.GetProperty("lng").GetDouble().Should().Be(_centerLng);
    }

    [Fact]
    public async Task Agenda_No_Revela_La_Direccion_Ni_Un_Punto_Derivado_De_Ella_CA_050_E02()
    {
        await using var host = await Spec050Host.StartAsync();
        await SetCenterAsync(host);
        var visit = await host.ConfirmedVisitAsync();
        const double addressLat = 20.6199;
        const double addressLng = -100.4101;
        await host.Database.GetCollection<BsonDocument>("solicitudes").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", visit.RequestId),
            Builders<BsonDocument>.Update.Set("ubicacion", new BsonDocument { { "lat", addressLat }, { "lng", addressLng } }));

        using var response = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda", visit.Technician.Sub);

        var raw = await response.Content.ReadAsStringAsync();
        var zone = JsonElement.Parse(raw).GetProperty("items").EnumerateArray().Single().GetProperty("zona");
        zone.GetProperty("lat").GetDouble().Should().NotBe(addressLat);
        zone.GetProperty("lng").GetDouble().Should().NotBe(addressLng);
        raw.Should().NotContain("Calle Ficticia");
    }

    [Fact]
    public async Task Agenda_De_Una_Cita_En_Taller_O_Sin_Centro_Trae_Zona_Nula_CA_050_E03()
    {
        await using var host = await Spec050Host.StartAsync();
        var noCenter = await host.ConfirmedVisitAsync();
        using var withoutCenter = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda", noCenter.Technician.Sub);
        await SetCenterAsync(host);
        var workshop = await host.ConfirmedVisitAsync(workshop: true);

        using var inWorkshop = await host.SendAsync(HttpMethod.Get, "/api/v1/agenda", workshop.Technician.Sub);

        var homeItem = (await Spec020Host.ReadAsync(withoutCenter)).GetProperty("items").EnumerateArray().Single();
        homeItem.GetProperty("zona").ValueKind.Should().Be(JsonValueKind.Null, "la colonia no tiene centro registrado");
        var workshopItem = (await Spec020Host.ReadAsync(inWorkshop)).GetProperty("items").EnumerateArray().Single();
        workshopItem.GetProperty("modalidad").GetString().Should().Be("taller");
        workshopItem.GetProperty("zona").ValueKind.Should().Be(JsonValueKind.Null, "el técnico ya conoce su taller");
    }
}
