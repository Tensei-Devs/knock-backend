using Knock.Identity.Api.Modules.Safety.Data;
using Knock.Identity.Api.Modules.Safety.Domain;
using Knock.Identity.Api.Modules.Safety.Dtos;

namespace Knock.Identity.Api.Modules.Safety.Services;

/// <summary>
/// Consumidor de <c>VisitaBloqueada</c> (HU-038 CA3; spec 022, R-08 y enmienda 2026-12-03): abre en la cola de moderación un reporte de gravedad alta, uno por visita. La gravedad es la de partida para
/// ordenar la cola: no sanciona a nadie; la decisión sigue siendo de la persona moderadora (spec 053).
/// </summary>
internal sealed class BlockedVisitConsumer(ReportesStore store, TimeProvider clock)
{
    public const string EventType = "VisitaBloqueada";

    /// <summary><see langword="true"/> si lo abrió ahora, <see langword="false"/> si ya existía.</summary>
    public Task<bool> ConsumeAsync(BlockedVisitEventBody evento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evento);
        var now = clock.GetUtcNow().UtcDateTime;
        var created = new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        var report = new NewReport(evento.ClienteId!, evento.TecnicoUsuarioId, ReportReferenceKinds.Visit, evento.VisitaId, ReportRules.BlockedVisitReason, ReportRules.BlockedVisitText, [], created);
        return store.OpenFromBlockedVisitAsync(report, cancellationToken);
    }
}
