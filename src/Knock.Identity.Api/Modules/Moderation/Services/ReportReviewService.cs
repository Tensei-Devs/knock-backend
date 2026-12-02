using Knock.Identity.Api.Common.Errors;
using Knock.Identity.Api.Modules.Moderation.Data;
using Knock.Identity.Api.Modules.Moderation.Domain;
using Knock.Identity.Api.Modules.Moderation.Dtos;
using Knock.Identity.Api.Modules.Panel;
using MongoDB.Bson;

namespace Knock.Identity.Api.Modules.Moderation.Services;

/// <summary>
/// Cola y decisión de reportes (spec 053, REP-04 y REP-05). La cola muestra motivo y texto, nunca teléfono ni dirección (R-19). La decisión asigna la gravedad, deriva la respuesta (D-06), la aplica
/// con <see cref="IReportDecisionEffects"/> y deja la auditoría, en una sola transacción (R-22). Un moderador no puede decidir un reporte que lo involucra (spec 059, R-07).
/// </summary>
internal sealed class ReportReviewService(
    IReportReviewStore store,
    IReportDecisionEffects effects,
    IPanelApi panel,
    TimeProvider clock,
    IReportEvidenceLinks? evidenceLinks = null)
{
    private static readonly string[] _pendingStates = ["abierto", "en_apelacion"];

    /// <summary>REP-04: por gravedad y antigüedad; por omisión los reportes pendientes de los últimos 30 días.</summary>
    public async Task<ReportQueuePage> ListAsync(ReportQueueQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (from, to) = ReviewRules.Range(query.Desde?.UtcDateTime, query.Hasta?.UtcDateTime, clock.GetUtcNow().UtcDateTime);
        IReadOnlyList<string> states = query.Estado is null ? _pendingStates : [query.Estado];
        var rows = await store.ListAsync(query.Gravedad, states, from, to, ReviewCursor.Parse(query.Cursor), query.Limite + 1, cancellationToken);
        var page = rows.Take(query.Limite).ToList();
        return new ReportQueuePage(
            [.. page.Select(ToItem)],
            rows.Count > query.Limite ? new ReviewCursor(page[^1].Rank, page[^1].CreatedAt, page[^1].Id).Encode() : null);
    }

    /// <summary>
    /// PAN-02 (REP-06): el detalle de un reporte con el texto de su apelación y los enlaces de su evidencia. Cada consulta deja <c>reporte_consultado</c> (quién y qué reporte, nunca los textos) ANTES de entregar
    /// el texto: si no se puede registrar, nadie lo lee. 400 si el identificador está mal formado; 404 <c>report_not_found</c>; 503 <c>audit_unavailable</c>.
    /// </summary>
    public async Task<ReportDetail> GetAsync(ReviewActor actor, string id, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (id is not { Length: 24 } || !ObjectId.TryParse(id, out var objectId))
        {
            throw new DomainException(DomainErrorKind.BadRequest, "The report id is not valid.", ModerationErrorCodes.InvalidReportIdCode);
        }

        var detail = await store.FindDetailAsync(objectId, cancellationToken) ?? throw new DomainException(DomainErrorKind.NotFound, "The report does not exist.", ModerationErrorCodes.ReportNotFoundCode);
        await panel.RecordActionAsync(ModerationAuditEvents.ReportViewed, PanelApiAuditValues.ResultAllowed, actor.Sub, actor.Sid, PanelApiPermissions.ReportsResolve, id, cancellationToken);
        var links = evidenceLinks is null || detail.EvidenceIds.Count == 0 ? [] : await evidenceLinks.CreateAsync(detail.EvidenceIds, actor.Sub, cancellationToken);
        var item = ToItem(detail.Report);
        return new ReportDetail(
            item.Id,
            item.Motivo,
            item.Descripcion,
            item.Gravedad,
            item.Estado,
            item.CreadoEn,
            item.Prioridad,
            detail.Report.Reference is { } reference ? new ReportReferenceView(reference.Kind, reference.Id, reference.Text, reference.Function) : null,
            detail.Report.Appeal is { } appeal ? item.Apelacion! with { Texto = appeal.Text } : null,
            links);
    }

    private static ReportQueueItem ToItem(QueuedReport r) => new(
        r.Id.ToString(),
        r.Reason,
        r.Text,
        r.Severity,
        r.State,
        r.CreatedAt,
        r.Priority,
        r.Reference is { } reference ? new ReportReferenceView(reference.Kind, reference.Id) : null,
        r.Appeal is { } appeal ? new ReportAppealView(appeal.Origin, ReportAppealStates.From(appeal.Decision), appeal.PresentedAt) : null);

    /// <summary>REP-05. 404 <c>report_not_found</c>, 409 <c>report_already_decided</c>, 403 <c>self_review_not_allowed</c>, 503 <c>audit_unavailable</c>.</summary>
    public async Task<ReportDecisionResult> DecideAsync(ReviewActor actor, string id, ReportDecisionBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(body);
        var objectId = ObjectId.Parse(id);
        var parties = await store.FindPartiesAsync(objectId, cancellationToken) ?? throw new DomainException(DomainErrorKind.NotFound, "The report does not exist.", ModerationErrorCodes.ReportNotFoundCode);
        if ((parties.ReportedId is not null && string.Equals(actor.Sub, parties.ReportedId, StringComparison.OrdinalIgnoreCase)) || string.Equals(actor.Sub, parties.ReporterId, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(DomainErrorKind.Forbidden, "A moderator cannot decide a report about themselves.", CommonErrorCodes.SelfReview);
        }

        var severity = body.Gravedad!;
        // PAN-04: sin persona reportada (respuesta del asistente) se registra la gravedad y el motivo, pero la respuesta no toca ninguna cuenta.
        var response = parties.ReportedId is null ? ReportResponses.NoEffect : ReportSeverities.ResponseFor(severity);
        var now = VerificationReviewService.Truncate(clock.GetUtcNow().UtcDateTime);
        IReadOnlyList<string> sessionIds = [];
        var priority = ReportPriorities.Normal;
        var result = await store.DecideAsync(
            new ReportDecisionRecord(objectId, severity, response, body.Motivo!.Trim(), actor.Sub, now),
            async (session, decided) =>
            {
                var applied = await effects.ApplyAsync(session, new ReportDecisionApplied(id, severity, response, decided.ReporterId, decided.ReportedId, actor.Sub), cancellationToken);
                sessionIds = applied.SessionIds;
                priority = ReportPriorities.For(severity, applied.ReportedIsClient);
                return priority;
            },
            session => panel.RecordActionInTransactionAsync(session, ModerationAuditEvents.ReportDecided, severity, actor.Sub, id, cancellationToken),
            cancellationToken);
        if (result.Outcome == DecisionStoreOutcome.Decided)
        {
            await effects.AfterCommitAsync(sessionIds, cancellationToken);
        }

        return result.Outcome switch
        {
            DecisionStoreOutcome.Decided => new ReportDecisionResult(id, "decidido", severity, response, priority),
            DecisionStoreOutcome.AlreadyDecided => throw new DomainException(DomainErrorKind.Conflict, "The report was already decided.", ModerationErrorCodes.ReportAlreadyDecidedCode),
            _ => throw new DomainException(DomainErrorKind.NotFound, "The report does not exist.", ModerationErrorCodes.ReportNotFoundCode),
        };
    }
}
