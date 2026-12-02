using System.Globalization;
using Knock.Market.Api.Common.TareasProgramadas;
using Knock.Market.Api.Modules.Requests.Data;
using Knock.Market.Api.Modules.Requests.Domain;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Requests.Services;

/// <summary>
/// Los recordatorios de una visita confirmada (spec 050, REC-01; spec 054, TAR-03): 24 horas y 1 hora antes de su fecha y hora, con clave <c>{visitaId}:{fechaHora}:{horas}</c>. Reprogramar, cancelar o terminar la visita deja sin
/// efecto los pendientes: la tarea compara la clave con la visita al correr y no emite nada si ya no es <c>confirmada</c> o cambió de fecha y hora.
/// </summary>
internal static class RecordatoriosDeVisita
{
    public const string TaskType = "RecordarVisita";
    public const string EventType = "VisitaRecordatorio";
    private const string _stamp = "yyyyMMddHHmm";

    public static readonly IReadOnlyList<int> Hours = [24, 1];

    /// <summary>La clave de negocio del recordatorio de <paramref name="hours"/> horas de la cita de <paramref name="day"/> y <paramref name="time"/>.</summary>
    public static string Key(ObjectId visitId, string day, string time, int hours) =>
        string.Create(CultureInfo.InvariantCulture, $"{visitId}:{VisitScheduleRules.AppointmentUtc(day, time).ToString(_stamp, CultureInfo.InvariantCulture)}:{hours}");

    /// <summary>Programa los recordatorios que todavía no pasaron (ninguno si la cita es dentro de menos de una hora); la misma clave no se duplica.</summary>
    public static async Task ScheduleAsync(TareasProgramadasStore tasks, IClientSessionHandle? session, ObjectId visitId, string day, string time, DateTime nowUtc, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        var appointment = VisitScheduleRules.AppointmentUtc(day, time);
        foreach (var hours in Hours)
        {
            var due = appointment.AddHours(-hours);
            if (due > nowUtc)
            {
                await tasks.ScheduleByKeyAsync(session, TaskType, Key(visitId, day, time, hours), due, nowUtc, cancellationToken);
            }
        }
    }

    public static bool TryParse(string key, out ObjectId visitId, out string stamp, out int hours)
    {
        visitId = default;
        stamp = string.Empty;
        hours = 0;
        var parts = key.Split(':');
        if (parts.Length != 3 || !ObjectId.TryParse(parts[0], out visitId) || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out hours) || !Hours.Contains(hours))
        {
            return false;
        }

        stamp = parts[1];
        return true;
    }

    public static string StampOf(string day, string time) => VisitScheduleRules.AppointmentUtc(day, time).ToString(_stamp, CultureInfo.InvariantCulture);
}

/// <summary>
/// Tarea <c>RecordarVisita</c> (spec 054, TAR-03): emite <c>VisitaRecordatorio</c> (solo identificadores y las horas) si la visita sigue <c>confirmada</c> con la misma fecha y hora de la clave; si no, no hace nada.
/// El <c>_id</c> del evento es la clave de la tarea, así que repetir la tarea no duplica el recordatorio.
/// </summary>
internal sealed class RecordarVisita(VisitStore visits, VisitScheduleStore schedule, TimeProvider clock) : IManejadorDeTarea
{
    public string Tipo => RecordatoriosDeVisita.TaskType;

    public async Task HandleAsync(TareaReservada task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (!RecordatoriosDeVisita.TryParse(task.ClaveNegocio, out var id, out var stamp, out var hours))
        {
            throw new FormatException("Invalid reminder task key.");
        }

        if (await visits.FindAsync(id, cancellationToken) is not { Estado: VisitRules.Confirmed } visit || RecordatoriosDeVisita.StampOf(visit.Day, visit.Time) != stamp)
        {
            return;
        }

        await schedule.WriteReminderAsync(visit, hours, task.ClaveNegocio, clock.GetUtcNow().UtcDateTime, cancellationToken);
    }
}
