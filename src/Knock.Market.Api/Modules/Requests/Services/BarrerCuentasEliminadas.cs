using Knock.Market.Api.Common.TareasProgramadas;
using Knock.Market.Api.Modules.Requests.Data;

namespace Knock.Market.Api.Modules.Requests.Services;

/// <summary>
/// Tarea recurrente <c>BarrerCuentasEliminadas</c> (spec 020, enmienda del 2026-11-29; mecanismo de la spec 054): corre <see cref="DeletedAccountsSweeper"/> y programa el siguiente
/// barrido con una clave nueva. La primera la programa <c>db/020-z-cuentas-eliminadas.js</c>.
/// </summary>
internal sealed class BarrerCuentasEliminadas(DeletedAccountsSweeper sweeper, TareasProgramadasStore tasks, TimeProvider clock) : IManejadorDeTarea
{
    public const string TypeName = "BarrerCuentasEliminadas";

    /// <summary>Minutos entre dos barridos.</summary>
    public const int IntervalMinutes = 60;

    public string Tipo => TypeName;

    public async Task HandleAsync(TareaReservada task, CancellationToken cancellationToken)
    {
        await sweeper.SweepAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var next = now.AddMinutes(IntervalMinutes);
        await tasks.ScheduleByKeyAsync(null, TypeName, "recurrente:" + new DateTimeOffset(next, TimeSpan.Zero).ToUnixTimeSeconds(), next, now, cancellationToken);
    }
}
