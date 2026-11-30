using Knock.Contracts.Moderation;

namespace Knock.Messaging.Api.Modules.Conversaciones.Domain;

/// <summary>
/// Traducción de la moderación al error del envío (spec 030, R-13; spec 031, R-13): rechazo 422, tope diario 429 y cualquier otra cosa que no sea «permitido» 503, con el
/// <c>Retry-After</c> que calculó el moderador. Falla cerrado (constitución §2.13).
/// </summary>
internal static class RechazoDeModeracion
{
    public static DomainException? De(ModerationResult result) => result.Outcome switch
    {
        ModerationOutcome.Allowed => null,
        ModerationOutcome.Rejected => new DomainException(DomainErrorKind.Unprocessable, "The message was rejected by moderation.", CodigosDeConversacion.ContentRejectedCode),
        ModerationOutcome.LimitReached => new DomainException(DomainErrorKind.TooManyRequests, "The daily moderation limit was reached.", CodigosDeConversacion.ModerationLimitCode)
        {
            RetryAfterSeconds = result.RetryAfterSeconds,
        },
        _ => new DomainException(DomainErrorKind.ServiceUnavailable, "Moderation is not available.", CodigosDeConversacion.ModerationUnavailableCode)
        {
            RetryAfterSeconds = result.RetryAfterSeconds,
        },
    };
}
