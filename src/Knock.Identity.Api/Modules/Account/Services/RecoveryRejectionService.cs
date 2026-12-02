using Knock.Identity.Api.Common.Errors;
using Knock.Identity.Api.Modules.Account.Data;
using Knock.Identity.Api.Modules.Account.Domain;
using Knock.Identity.Api.Modules.Panel;

namespace Knock.Identity.Api.Modules.Account.Services;

/// <summary>
/// La persona titular rechaza un caso de recuperación de acceso de su cuenta (spec 039, SEL-03; <c>POST /api/v1/me/recuperaciones/{id}/rechazo</c>). El caso pasa a <c>rechazado_por_titular</c>: la recuperación queda
/// invalidada (no se ejecuta ni vuelve a aprobarse) y queda el registro <c>recuperacion_rechazada_por_titular</c> en <c>panel_auditoria</c>, sin ningún dato del caso. La persona es siempre la del <c>sub</c> del token:
/// un caso que no existe o es de otra persona responde igual (404), sin revelarlo; uno ya ejecutado, vencido o decidido, 409 <c>recovery_not_pending</c>.
/// </summary>
internal sealed class RecoveryRejectionService(IAccountStore store, IPanelApi panel, TimeProvider clock)
{
    public const string AuditEvent = "recuperacion_rechazada_por_titular";
    public const string NotPendingCode = "recovery_not_pending";
    public const string NotFoundCode = "recovery_not_found";

    public async Task RejectAsync(string sub, string recoveryId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sub);
        var account = await store.FindBySubAsync(sub, cancellationToken) ?? throw NotFound();
        var outcome = await store.RejectRecoveryByHolderAsync(account.Id, recoveryId, clock.GetUtcNow().UtcDateTime, cancellationToken);
        switch (outcome)
        {
            case RecoveryRejectOutcome.NotFound:
                throw NotFound();
            case RecoveryRejectOutcome.NotPending:
                throw new DomainException(DomainErrorKind.Conflict, "The recovery case is no longer pending.", NotPendingCode);
        }

        await panel.RecordActionAsync(AuditEvent, PanelApiAuditValues.ResultAllowed, sub, null, null, recoveryId, cancellationToken);
    }

    private static DomainException NotFound() => new(DomainErrorKind.NotFound, "The recovery case does not exist.", NotFoundCode);
}
