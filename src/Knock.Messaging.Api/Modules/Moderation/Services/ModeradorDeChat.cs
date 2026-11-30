using Knock.Contracts.Moderation;

namespace Knock.Messaging.Api.Modules.Moderation.Services;

/// <summary>
/// Adapta el contrato de la spec 031 al <see cref="IContentModerator"/> que usa el envío de mensajes (spec 030, R-13), con el contexto <c>mensaje_chat</c>. La persona sale del <c>sub</c> del token;
/// sin sesión no hay tope por persona que aplicar y se falla cerrado. El chat no recibe imágenes.
/// </summary>
internal sealed class ModeradorDeChat(IContentModeration moderation, IHttpContextAccessor accessor, TimeProvider clock) : IContentModerator
{
    public async Task<ModerationResult> ReviewTextAsync(string text, CancellationToken cancellationToken)
    {
        var verdict = accessor.HttpContext?.User.FindFirst("sub")?.Value is { Length: > 0 } user
            ? await moderation.ModerateTextAsync(new TextModerationRequest(text, ModerationContext.MensajeChat, user), cancellationToken)
            : ModerationVerdict.Failed(ModerationReasonCodes.Unavailable);
        var problem = ModerationProblemMapper.Map(verdict, isImage: false, clock.GetUtcNow());
        var outcome = verdict.Decision switch
        {
            ModerationDecision.Approved => ModerationOutcome.Allowed,
            ModerationDecision.Rejected => ModerationOutcome.Rejected,
            _ when problem?.Status == StatusCodes.Status429TooManyRequests => ModerationOutcome.LimitReached,
            _ => ModerationOutcome.Unavailable,
        };
        return new ModerationResult(outcome, verdict.Categories.Count > 0 ? verdict.Categories[0] : null, problem?.RetryAfterSeconds);
    }

    public Task<ModerationResult> ReviewImageAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken) =>
        Task.FromResult(new ModerationResult(ModerationOutcome.Unavailable));
}
