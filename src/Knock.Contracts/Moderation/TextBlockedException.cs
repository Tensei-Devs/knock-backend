namespace Knock.Contracts.Moderation;

/// <summary>El texto que se iba a publicar no pasó la moderación (spec 031, R-13). Nunca lleva el texto.</summary>
public sealed class TextBlockedException : Exception
{
    public TextBlockedException()
        : this("The text did not pass moderation.")
    {
    }

    public TextBlockedException(string message)
        : base(message)
    {
    }

    public TextBlockedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public TextBlockedException(ModerationOutcome outcome, int? retryAfterSeconds)
        : this()
    {
        Outcome = outcome;
        RetryAfterSeconds = retryAfterSeconds;
    }

    public ModerationOutcome Outcome { get; }

    public int? RetryAfterSeconds { get; }
}
