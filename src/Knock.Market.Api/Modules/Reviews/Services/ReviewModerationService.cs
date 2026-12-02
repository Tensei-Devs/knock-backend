using System.Collections.Concurrent;
using Knock.Market.Api.Common.Errors;
using Knock.Market.Api.Modules.Media;
using Knock.Market.Api.Modules.Reviews.Data;
using Knock.Market.Api.Modules.Reviews.Domain;
using Knock.Market.Api.Modules.Reviews.Dtos;
using MongoDB.Bson;

namespace Knock.Market.Api.Modules.Reviews.Services;

/// <summary>Generación de la caché de lectura de cada técnico (spec 061, R-05): subirla deja sin uso todas las páginas guardadas de esa réplica, sea cual sea su cursor o límite.</summary>
internal static class ReviewCacheGenerations
{
    private static readonly ConcurrentDictionary<ObjectId, long> _generations = new();

    public static long Current(ObjectId technicianId) => _generations.TryGetValue(technicianId, out var value) ? value : 0;

    public static void Bump(ObjectId technicianId) => _generations.AddOrUpdate(technicianId, 1, (_, value) => value + 1);
}

/// <summary>
/// Ocultar y volver a mostrar una opinión desde el panel (spec 061). La persona es la del <c>sub</c> del token del panel. No toca MongoDB: pasa por <see cref="IReviewStore"/>, que recalcula la reputación
/// y escribe el evento en la misma transacción. Una opinión que no cambia no sube la generación de la caché ni escribe otro evento.
/// </summary>
internal sealed class ReviewModerationService(IReviewStore store, TimeProvider clock, IServiceProvider? services = null)
{
    public Task HideAsync(string moderatorId, ObjectId reviewId, string reason, CancellationToken cancellationToken) =>
        SetAsync(moderatorId, reviewId, true, reason.Trim(), cancellationToken);

    public Task ShowAsync(string moderatorId, ObjectId reviewId, CancellationToken cancellationToken) =>
        SetAsync(moderatorId, reviewId, false, null, cancellationToken);

    /// <summary>
    /// OPI-01 y OPI-02 (spec 061): el detalle de la opinión, oculta o no, sin quien la escribió. Antes de entregarlo deja <c>OpinionConsultada</c> en la bandeja (quién y qué opinión, sin ningún dato de la
    /// opinión): si no se puede escribir, nadie la lee. Las fotos salen como enlaces de lectura de 5 minutos de las imágenes de trabajo listas (spec 032, R-16); una que no lo es no sale. 404 <c>review_not_found</c>.
    /// </summary>
    public async Task<AdminReviewDetail> GetAsync(string moderatorId, ObjectId reviewId, CancellationToken cancellationToken)
    {
        var review = await store.FindDetailAsync(reviewId, cancellationToken) ?? throw new DomainException(DomainErrorKind.NotFound, "The review does not exist.", ReviewRules.ReviewNotFoundCode);
        await store.RecordViewedAsync(reviewId, review.TechnicianId, moderatorId, clock.GetUtcNow().UtcDateTime, cancellationToken);
        var photos = await PhotosAsync(review.PhotoIds, moderatorId, cancellationToken);
        return new AdminReviewDetail(
            review.Id.ToString(),
            review.TechnicianId.ToString(),
            review.Stars,
            review.Comment,
            photos,
            review.CreatedAtUtc,
            review.Hidden,
            review.HiddenAtUtc,
            review.HiddenReason,
            review.Answer);
    }

    private async Task<IReadOnlyList<AdminReviewPhoto>> PhotosAsync(IReadOnlyList<string> photoIds, string moderatorId, CancellationToken cancellationToken)
    {
        var ids = photoIds.Select(id => Guid.TryParseExact(id, "D", out var parsed) || Guid.TryParseExact(id, "N", out parsed) ? parsed : (Guid?)null).OfType<Guid>().ToList();
        // IMediaApi se resuelve solo si hay fotos que enlazar: ocultar y mostrar no necesitan el almacenamiento privado.
        if (ids.Count == 0 || services?.GetService(typeof(IMediaApi)) is not IMediaApi media)
        {
            return [];
        }

        return [.. (await media.CreateReadLinksAsync(ids, "trabajo", moderatorId, cancellationToken)).Select(link => new AdminReviewPhoto(link.Url.ToString()))];
    }

    private async Task SetAsync(string moderatorId, ObjectId reviewId, bool hidden, string? reason, CancellationToken cancellationToken)
    {
        var result = await store.SetHiddenAsync(reviewId, hidden, reason, moderatorId, clock.GetUtcNow().UtcDateTime, cancellationToken);
        if (result.Outcome == ReviewModerationOutcome.NotFound)
        {
            throw new DomainException(DomainErrorKind.NotFound, "The review does not exist.", ReviewRules.ReviewNotFoundCode);
        }

        if (result.Outcome == ReviewModerationOutcome.Changed && result.TechnicianId is { } technician)
        {
            ReviewCacheGenerations.Bump(technician);
        }
    }
}
