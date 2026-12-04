using Knock.Contracts.Moderation;

namespace Knock.UnitTest.Tecnicos;

/// <summary>Moderador de prueba con una decisión fija; guarda lo que se le pidió revisar.</summary>
internal sealed class FixedModerator(ModerationOutcome outcome = ModerationOutcome.Allowed) : IContentModerator
{
    public List<string> Texts { get; } = [];

    public Task<ModerationResult> ReviewTextAsync(string text, CancellationToken cancellationToken)
    {
        Texts.Add(text);
        return Task.FromResult(new ModerationResult(outcome));
    }

    public Task<ModerationResult> ReviewImageAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken) =>
        Task.FromResult(new ModerationResult(outcome));
}
