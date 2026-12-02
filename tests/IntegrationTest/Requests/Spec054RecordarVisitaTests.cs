extern alias MarketApi;

using AwesomeAssertions;
using MarketApi::Knock.Market.Api.Common.TareasProgramadas;
using MarketApi::Knock.Market.Api.Modules.Requests.Domain;
using MarketApi::Knock.Market.Api.Modules.Requests.Services;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Requests;

/// <summary>
/// Spec 054 (TAR-03, CA-E02 y CA-E03) y spec 050 (REC-01) sobre MongoDB real: al confirmarse la visita se programan los recordatorios de 24 horas y 1 hora; la tarea emite uno solo por clave; una visita reprogramada,
/// cancelada o terminada deja sin efecto los pendientes. Solo datos ficticios.
/// </summary>
public sealed class Spec054RecordarVisitaTests
{
    private static async Task<List<BsonDocument>> TasksAsync(Spec020Host host) =>
        await host.Database.GetCollection<BsonDocument>("tareas_programadas").Find(Builders<BsonDocument>.Filter.Eq("tipo", "RecordarVisita")).ToListAsync();

    private static async Task RunAsync(Spec020Host host, BsonDocument task)
    {
        using var scope = host.Services.CreateScope();
        var handler = scope.ServiceProvider.GetServices<IManejadorDeTarea>().OfType<RecordarVisita>().Single();
        await handler.HandleAsync(new TareaReservada(task["_id"].AsObjectId, "RecordarVisita", task["claveNegocio"].AsString, "lease", 0), CancellationToken.None);
    }

    [Fact]
    public async Task Una_Visita_Confirmada_Programa_Dos_Recordatorios_Y_Cada_Uno_Se_Emite_Una_Sola_Vez_CA_054_E02()
    {
        await using var host = await Spec050Host.StartAsync();
        var visit = await host.ConfirmedVisitAsync();
        var day = DateTime.UtcNow.AddDays(3).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        await host.Database.GetCollection<BsonDocument>("visitas").UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", visit.VisitId), Builders<BsonDocument>.Update.Set("dia", day).Set("hora", "12:00"));
        using (var scope = host.Services.CreateScope())
        {
            var tasks = scope.ServiceProvider.GetRequiredService<MarketApi::Knock.Market.Api.Modules.Requests.Data.TareasProgramadasStore>();
            await RecordatoriosDeVisita.ScheduleAsync(tasks, null, visit.VisitId, day, "12:00", DateTime.UtcNow, CancellationToken.None);
            await RecordatoriosDeVisita.ScheduleAsync(tasks, null, visit.VisitId, day, "12:00", DateTime.UtcNow, CancellationToken.None);
        }

        var stamp = RecordatoriosDeVisita.StampOf(day, "12:00");
        var scheduled = (await TasksAsync(host)).Where(t => t["claveNegocio"].AsString.Contains(":" + stamp + ":", StringComparison.Ordinal)).ToList();
        scheduled.Select(t => t["claveNegocio"].AsString.Split(':')[2]).Should().BeEquivalentTo("24", "1");

        foreach (var task in scheduled.Concat(scheduled).ToList())
        {
            await RunAsync(host, task);
        }

        var emitted = await host.OutboxEventsOfTypeAsync("VisitaRecordatorio");
        emitted.Should().HaveCount(2);
        emitted.Select(e => e["datos"]["horas"].AsInt32).Should().BeEquivalentTo([24, 1]);
        emitted.Should().OnlyContain(e => e["estado"] == "pendiente");
    }

    [Theory]
    [InlineData("cancelada")]
    [InlineData("terminada")]
    [InlineData("reprogramada")]
    public async Task Una_Visita_Cancelada_Terminada_O_Reprogramada_No_Emite_Los_Pendientes_CA_054_E03(string change)
    {
        await using var host = await Spec050Host.StartAsync();
        var visit = await host.ConfirmedVisitAsync();
        var day = DateTime.UtcNow.AddDays(3).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var visits = host.Database.GetCollection<BsonDocument>("visitas");
        await visits.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", visit.VisitId), Builders<BsonDocument>.Update.Set("dia", day).Set("hora", "12:00"));
        using (var scope = host.Services.CreateScope())
        {
            await RecordatoriosDeVisita.ScheduleAsync(
                scope.ServiceProvider.GetRequiredService<MarketApi::Knock.Market.Api.Modules.Requests.Data.TareasProgramadasStore>(), null, visit.VisitId, day, "12:00", DateTime.UtcNow, CancellationToken.None);
        }

        var update = change == "reprogramada" ? Builders<BsonDocument>.Update.Set("hora", "15:30") : Builders<BsonDocument>.Update.Set("estado", change);
        await visits.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", visit.VisitId), update);

        foreach (var task in await TasksAsync(host))
        {
            await RunAsync(host, task);
        }

        (await host.OutboxEventsOfTypeAsync("VisitaRecordatorio")).Should().BeEmpty();
    }

    [Fact]
    public async Task Una_Cita_Dentro_De_Menos_De_Una_Hora_No_Programa_Ningun_Recordatorio_CA_054_E02()
    {
        await using var host = await Spec050Host.StartAsync();
        var visit = await host.ConfirmedVisitAsync();
        var local = VisitScheduleRules.ToLocal(DateTime.UtcNow.AddMinutes(30));
        using var scope = host.Services.CreateScope();

        await RecordatoriosDeVisita.ScheduleAsync(
            scope.ServiceProvider.GetRequiredService<MarketApi::Knock.Market.Api.Modules.Requests.Data.TareasProgramadasStore>(), null, visit.VisitId, local.Day, local.Time, DateTime.UtcNow, CancellationToken.None);

        var stamp = RecordatoriosDeVisita.StampOf(local.Day, local.Time);
        (await TasksAsync(host)).Where(t => t["claveNegocio"].AsString.Contains(":" + stamp + ":", StringComparison.Ordinal)).Should().BeEmpty();
    }
}
