using System.Net;
using AwesomeAssertions;
using Knock.IntegrationTest.Requests;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Tecnicos;

/// <summary>
/// Spec 046, enmienda «dejar de ser técnico» (PRO-D01 a PRO-D03, CA-E01, CA-E03 y CA-E04) sobre MongoDB real: <c>DELETE /api/v1/tecnicos/me</c> quita solo el perfil profesional, retira cotizaciones, cancela visitas
/// confirmadas, deja los avisos de texto fijo y el evento <c>TecnicoEliminado</c>, y permite un registro nuevo. Solo datos ficticios.
/// </summary>
public sealed class Spec046DejarDeSerTecnicoTests
{
    private const string _route = "/api/v1/tecnicos/me";

    private static async Task<(string Sub, string Id)> RegisterAsync(Spec020Host host)
    {
        var sub = Guid.NewGuid().ToString("D");
        using var response = await host.SendAsync(HttpMethod.Post, "/api/v1/tecnicos", sub, new Dictionary<string, object?>
        {
            ["nombre"] = "Ana Pruebas",
            ["oficios"] = new[] { Spec020Host.Plumbing },
            ["atencion"] = "domicilio",
            ["radioKm"] = 5,
            ["coloniaId"] = host.ColoniaId.ToString(),
            ["aceptaTerminos"] = true,
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (sub, (await Spec020Host.ReadAsync(response)).GetProperty("id").GetString()!);
    }

    private static Task<HttpResponseMessage> DeleteAsync(Spec020Host host, string sub, object? body = null) =>
        host.SendAsync(HttpMethod.Delete, _route, sub, body ?? new { confirmacion = "ELIMINAR" });

    private static async Task SeedVisitAsync(Spec020Host host, string client, string technician, ObjectId technicianId, string state)
    {
        await host.Database.GetCollection<BsonDocument>("visitas").InsertOneAsync(new BsonDocument
        {
            { "_id", ObjectId.GenerateNewId() }, { "solicitudId", ObjectId.GenerateNewId() }, { "cotizacionId", ObjectId.GenerateNewId() }, { "clienteId", client },
            { "tecnicoUsuarioId", technician }, { "tecnicoId", technicianId }, { "modalidad", "domicilio" }, { "dia", "2099-01-02" }, { "hora", "10:00" }, { "tope", 500 }, { "estado", state },
        });
    }

    [Fact]
    public async Task Quita_El_Perfil_Retira_Cotizaciones_Cancela_Visitas_Y_Deja_Los_Avisos_CA_046_E01()
    {
        await using var host = await Spec020Host.StartAsync();
        var (sub, id) = await RegisterAsync(host);
        var client = Guid.NewGuid().ToString("D");
        var request = ObjectId.GenerateNewId();
        await host.Database.GetCollection<BsonDocument>("solicitudes").InsertOneAsync(new BsonDocument { { "_id", request }, { "clienteId", client }, { "estado", "cotizando" } });
        await host.Database.GetCollection<BsonDocument>("cotizaciones").InsertOneAsync(
            new BsonDocument { { "_id", ObjectId.GenerateNewId() }, { "solicitudId", request }, { "tecnicoUsuarioId", sub }, { "estado", "enviada" } });
        await SeedVisitAsync(host, client, sub, ObjectId.Parse(id), "confirmada");

        using var response = await DeleteAsync(host, sub);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var profile = await host.Database.GetCollection<BsonDocument>("tecnicos").Find(Builders<BsonDocument>.Filter.Eq("_id", ObjectId.Parse(id))).SingleAsync();
        profile["estado"].AsString.Should().Be("eliminado");
        profile["nombre"].AsString.Should().Be("Técnico eliminado");
        profile["oculto"].AsBoolean.Should().BeTrue();
        (await host.Database.GetCollection<BsonDocument>("cotizaciones").Find(Builders<BsonDocument>.Filter.Eq("tecnicoUsuarioId", sub)).SingleAsync())["estado"].AsString.Should().Be("retirada");
        (await host.Database.GetCollection<BsonDocument>("visitas").Find(Builders<BsonDocument>.Filter.Eq("tecnicoUsuarioId", sub)).SingleAsync())["estado"].AsString.Should().Be("cancelada");
        var outbox = host.Database.GetCollection<BsonDocument>("outbox");
        var deleted = await outbox.Find(Builders<BsonDocument>.Filter.Eq("tipo", "TecnicoEliminado")).SingleAsync();
        deleted["datos"].AsBsonDocument.ToJson().Should().Contain(sub);
        var notice = await outbox.Find(Builders<BsonDocument>.Filter.Eq("tipo", "AvisoNoDisponible")).SingleAsync();
        notice["datos"]["aviso"].AsString.Should().Be("tecnico_no_disponible");
        notice["datos"]["destinatarioId"].AsString.Should().Be(client);
        notice.ToJson().Should().NotContain("Ana Pruebas", "el aviso no lleva el nombre de la persona");
        using var lookup = await host.SendAsync(HttpMethod.Get, "/api/v1/tecnicos/me", sub);
        lookup.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Una_Cuenta_Sin_Perfil_Responde_404_Y_Repetir_No_Duplica_Avisos_CA_046_E03_CA_046_E04()
    {
        await using var host = await Spec020Host.StartAsync();
        var (sub, _) = await RegisterAsync(host);

        using var withoutProfile = await DeleteAsync(host, host.ClientSub);
        using var first = await DeleteAsync(host, sub);
        using var second = await DeleteAsync(host, sub);

        withoutProfile.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Spec020Host.ReadAsync(withoutProfile)).GetProperty("code").GetString().Should().Be("not_a_technician");
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        second.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await host.Database.GetCollection<BsonDocument>("outbox").CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq("tipo", "TecnicoEliminado"))).Should().Be(1);
    }

    [Fact]
    public async Task Sin_La_Confirmacion_Responde_422_Y_Con_Una_Visita_En_Curso_409_CA_046_E01()
    {
        await using var host = await Spec020Host.StartAsync();
        var (sub, id) = await RegisterAsync(host);
        await SeedVisitAsync(host, Guid.NewGuid().ToString("D"), sub, ObjectId.Parse(id), "en_curso");

        using var unconfirmed = await DeleteAsync(host, sub, new { confirmacion = "eliminar" });
        using var inProgress = await DeleteAsync(host, sub);

        unconfirmed.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        inProgress.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Spec020Host.ReadAsync(inProgress)).GetProperty("code").GetString().Should().Be("deletion_not_allowed");
        (await host.Database.GetCollection<BsonDocument>("tecnicos").Find(Builders<BsonDocument>.Filter.Eq("usuarioId", sub)).SingleAsync())["estado"].AsString.Should().NotBe("eliminado");
    }

    [Fact]
    public async Task Quien_Dejo_De_Ser_Tecnico_Puede_Registrarse_De_Nuevo_Con_Un_Perfil_Nuevo_PRO_D02()
    {
        await using var host = await Spec020Host.StartAsync();
        var (sub, oldId) = await RegisterAsync(host);
        using (var deleted = await DeleteAsync(host, sub))
        {
            deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var again = await host.SendAsync(HttpMethod.Post, "/api/v1/tecnicos", sub, new Dictionary<string, object?>
        {
            ["nombre"] = "Ana Pruebas",
            ["oficios"] = new[] { Spec020Host.Plumbing },
            ["atencion"] = "domicilio",
            ["radioKm"] = 5,
            ["coloniaId"] = host.ColoniaId.ToString(),
            ["aceptaTerminos"] = true,
        });

        again.StatusCode.Should().Be(HttpStatusCode.Created);
        (await Spec020Host.ReadAsync(again)).GetProperty("id").GetString().Should().NotBe(oldId);
    }
}
