using Knock.Contracts.Moderation;

namespace Knock.Messaging.Api.Modules.Conversaciones.Services;

/// <summary>
/// Moderación por omisión de Mensajería con la de la spec 031 apagada: siempre «no disponible», así que ningún mensaje se guarda sin revisión (falla cerrado, constitución §2.13).
/// Con <c>Moderacion:Habilitado</c> la reemplaza la real.
/// </summary>
internal sealed class ModeradorNoDisponible : IContentModerator
{
    public Task<ModerationResult> ReviewTextAsync(string text, CancellationToken cancellationToken) =>
        Task.FromResult(new ModerationResult(ModerationOutcome.Unavailable));

    public Task<ModerationResult> ReviewImageAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken) =>
        Task.FromResult(new ModerationResult(ModerationOutcome.Unavailable));
}
