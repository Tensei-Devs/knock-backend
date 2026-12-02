using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Knock.IntegrationTest.Requests;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Tecnicos;

/// <summary>
/// Spec 043, enmienda del 2026-12-01 (BLQ-01 a BLQ-03, CA-E01 a CA-E03): con sesión, el bloqueo en cualquier sentido saca al técnico del mapa, del autocompletado y de la búsqueda, y hace que su perfil y
/// subrutas respondan 404 <c>technician_not_found</c>; sin sesión nada cambia y la caché compartida no mezcla a las personas. MongoDB real; solo datos ficticios. Las corre el CI.
/// </summary>
public sealed class Spec043BloqueoSuperficiesTests
{
    private const string _mapPath = "/api/v1/mapa/tecnicos?norte=20.1&sur=20.0&este=-99.3&oeste=-99.4&zoom=14";

    private static async Task<(ObjectId Id, string Sub)> SeedTechnicianAsync(Spec020Host host, string businessName)
    {
        var id = ObjectId.GenerateNewId();
        var sub = Guid.NewGuid().ToString("D");
        await host.Database.GetCollection<BsonDocument>("tecnicos").InsertOneAsync(new BsonDocument
        {
            ["_id"] = id,
            ["usuarioId"] = sub,
            ["nombre"] = "Ana Pruebas",
            ["nombreNegocio"] = businessName,
            ["estado"] = "activo",
            ["oculto"] = false,
            ["oficios"] = new BsonArray { Spec020Host.Plumbing },
            ["atencion"] = "ambos",
            ["coloniaBaseId"] = host.ColoniaId.ToString(),
            ["radioAtencionKm"] = 5,
            ["nivelVerificacion"] = "basica",
            ["ubicacionBase"] = new BsonDocument { ["type"] = "Point", ["coordinates"] = new BsonArray { -99.35, 20.05 } },
        });
        return (id, sub);
    }

    private static Task BlockAsync(Spec020Host host, string blocker, string blocked) =>
        host.Database.GetCollection<BsonDocument>("bloqueos").InsertOneAsync(new BsonDocument
        {
            ["_id"] = $"{blocker}|{blocked}",
            ["bloqueaId"] = blocker,
            ["bloqueadoId"] = blocked,
            ["bloqueado"] = true,
            ["ocurridoEn"] = DateTime.UtcNow,
            ["eventoId"] = Guid.NewGuid().ToString("N"),
        });

    private static async Task<int> MapCountAsync(Spec020Host host, string? sub)
    {
        using var response = await host.SendAsync(HttpMethod.Get, _mapPath, sub);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await Spec020Host.ReadAsync(response)).GetProperty("grupos").EnumerateArray().Sum(g => g.GetProperty("cantidad").GetInt32());
    }

    private static async Task<string[]> SuggestionIdsAsync(Spec020Host host, string? sub)
    {
        using var response = await host.SendAsync(HttpMethod.Get, "/api/v1/tecnicos/autocompletar?q=bloqueo", sub);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return [.. (await Spec020Host.ReadAsync(response)).GetProperty("sugerencias").EnumerateArray().Where(s => s.GetProperty("tipo").GetString() == "negocio").Select(s => s.GetProperty("id").GetString()!)];
    }

    [Fact]
    public async Task Con_Sesion_El_Mapa_Y_El_Autocompletado_Omiten_Al_Tecnico_Bloqueado_Y_Sin_Sesion_Lo_Muestran_CA_043_E01()
    {
        await using var host = await Spec020Host.StartAsync();
        var blocked = await SeedTechnicianAsync(host, "Bloqueo Uno");
        var other = await SeedTechnicianAsync(host, "Bloqueo Dos");
        await BlockAsync(host, host.ClientSub, blocked.Sub);

        (await MapCountAsync(host, null)).Should().Be(2, "sin sesión nada cambia");
        (await MapCountAsync(host, host.ClientSub)).Should().Be(1);
        (await SuggestionIdsAsync(host, null)).Should().BeEquivalentTo(blocked.Id.ToString(), other.Id.ToString());
        (await SuggestionIdsAsync(host, host.ClientSub)).Should().BeEquivalentTo(other.Id.ToString());
    }

    [Fact]
    public async Task Dos_Personas_Con_La_Misma_Consulta_No_Mezclan_Sus_Resultados_En_La_Cache_CA_043_E03()
    {
        await using var host = await Spec020Host.StartAsync();
        var blocked = await SeedTechnicianAsync(host, "Bloqueo Uno");
        await SeedTechnicianAsync(host, "Bloqueo Dos");
        var bystander = Guid.NewGuid().ToString("D");
        await BlockAsync(host, host.ClientSub, blocked.Sub);

        var withBlock = await MapCountAsync(host, host.ClientSub);
        var withoutBlock = await MapCountAsync(host, bystander);
        var againWithBlock = await MapCountAsync(host, host.ClientSub);
        var ids = await SuggestionIdsAsync(host, host.ClientSub);
        var idsOfBystander = await SuggestionIdsAsync(host, bystander);

        (withBlock, withoutBlock, againWithBlock).Should().Be((1, 2, 1));
        ids.Should().HaveCount(1);
        idsOfBystander.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Con_Bloqueo_En_Cualquier_Sentido_El_Perfil_Y_Sus_Subrutas_Responden_404_CA_043_E02(bool viewerBlocksTechnician)
    {
        await using var host = await Spec020Host.StartAsync();
        var technician = await SeedTechnicianAsync(host, "Bloqueo Uno");
        var (blocker, blocked) = viewerBlocksTechnician ? (host.ClientSub, technician.Sub) : (technician.Sub, host.ClientSub);
        await BlockAsync(host, blocker, blocked);
        var prefix = $"/api/v1/tecnicos/{technician.Id}";
        var routes = new[] { prefix, prefix + "/servicios", prefix + "/fotos-trabajos", prefix + "/opiniones", $"{prefix}/llega-a-mi-colonia?colonia={host.ColoniaId}" };

        foreach (var route in routes)
        {
            using var response = await host.SendAsync(HttpMethod.Get, route, host.ClientSub);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, route);
            (await Spec020Host.ReadAsync(response)).GetProperty("code").GetString().Should().Be("technician_not_found", route);
        }

        using var anonymous = await host.SendAsync(HttpMethod.Get, prefix);
        using var stranger = await host.SendAsync(HttpMethod.Get, prefix + "/servicios", Guid.NewGuid().ToString("D"));
        anonymous.StatusCode.Should().Be(HttpStatusCode.OK, "sin sesión no hay a quién cruzar");
        stranger.StatusCode.Should().Be(HttpStatusCode.OK, "otra persona sin bloqueo lo sigue viendo");
    }

    [Fact]
    public async Task Con_Sesion_La_Busqueda_Omite_Al_Tecnico_Bloqueado_CA_043_E01()
    {
        await using var host = await Spec020Host.StartAsync();
        var blocked = await SeedTechnicianAsync(host, "Bloqueo Uno");
        var other = await SeedTechnicianAsync(host, "Bloqueo Dos");
        await host.Database.GetCollection<BsonDocument>("colonias").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", host.ColoniaId),
            Builders<BsonDocument>.Update.Set("activo", true).Set("centro", new BsonDocument { ["type"] = "Point", ["coordinates"] = new BsonArray { -99.35, 20.05 } }));
        await host.Database.GetCollection<BsonDocument>("sinonimos").InsertOneAsync(new BsonDocument { ["termino"] = "boiler", ["oficioClave"] = Spec020Host.Plumbing, ["version"] = 1 });
        await host.Database.GetCollection<BsonDocument>("catalogo_meta").InsertOneAsync(new BsonDocument { ["_id"] = "sinonimos", ["version"] = 1 });
        await host.Database.GetCollection<BsonDocument>("tecnicos").UpdateManyAsync(
            Builders<BsonDocument>.Filter.Empty,
            Builders<BsonDocument>.Update.Set("palabrasBusqueda", new BsonArray { "bloqueo" }).Set("nombrePublico", "Negocio ficticio").Set("calificacion", 4).Set("totalResenas", 1));
        await host.Database.GetCollection<BsonDocument>("tecnicos").Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Geo2DSphere("ubicacionBase")));
        await BlockAsync(host, host.ClientSub, blocked.Sub);
        var path = $"/api/v1/busqueda?q=boiler&coloniaId={host.ColoniaId}";

        using var blockedViewer = await host.SendAsync(HttpMethod.Get, path, host.ClientSub);
        using var bystander = await host.SendAsync(HttpMethod.Get, path, Guid.NewGuid().ToString("D"));

        blockedViewer.StatusCode.Should().Be(HttpStatusCode.OK);
        bystander.StatusCode.Should().Be(HttpStatusCode.OK);
        var mine = (await blockedViewer.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()).ToArray();
        var theirs = (await bystander.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()).ToArray();
        mine.Should().BeEquivalentTo(other.Id.ToString());
        theirs.Should().BeEquivalentTo(blocked.Id.ToString(), other.Id.ToString());
    }
}
