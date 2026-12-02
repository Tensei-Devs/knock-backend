using Knock.Identity.Api.Modules.Moderation.Domain;
using Knock.Identity.Api.Modules.Panel;
using Knock.Identity.Api.Modules.Safety;

namespace Knock.Identity.Api.Modules.Moderation.Services;

/// <summary>La respuesta de la gravedad (spec 053, R-20): traduce la respuesta derivada a la acción de Safety, que la aplica con la suspensión de la spec 059 y los avisos de la 054.</summary>
internal sealed class ReportDecisionEffects(ISafetyApi safety) : IReportDecisionEffects
{
    public Task<ReportActionResult> ApplyAsync(StoreTransaction transaction, ReportDecisionApplied decision, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(decision);
        // Un reporte sin persona reportada (respuesta del asistente) no tiene efecto sobre ninguna cuenta: solo avisa a quien reportó (spec 053, PAN-04).
        var action = decision.ReportedId is null ? ReportAction.NotifyOnly : decision.Response switch
        {
            ReportResponses.PreventiveSuspension => ReportAction.Suspend,
            ReportResponses.Hide => ReportAction.Hide,
            ReportResponses.Warning => ReportAction.Warn,
            _ => ReportAction.NotifyOnly,
        };
        return safety.ApplyReportDecisionAsync(transaction, action, decision.ReportId, decision.ReporterId, decision.ReportedId, decision.DeciderSub, cancellationToken);
    }

    public Task AfterCommitAsync(IReadOnlyList<string> sessionIds, CancellationToken cancellationToken) => safety.CancelSessionsAsync(sessionIds, cancellationToken);
}
