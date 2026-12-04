using Knock.Contracts.Moderation;
using Knock.Market.Api.Modules.Requests.Data;
using Knock.Market.Api.Modules.Requests.Domain;
using Knock.Market.Api.Modules.Tecnicos;
using MongoDB.Bson;

namespace Knock.Market.Api.Modules.Requests.Services;

internal interface IVisitPhotoPublication
{
    /// <summary>
    /// Deja las fotos públicas de la visita como dice su permiso vigente (spec 050, VIS-11). <see langword="false"/> si hay que reintentar porque la moderación no respondió.
    /// Repetirlo no duplica nada.
    /// </summary>
    Task<bool> SyncAsync(ObjectId visitId, CancellationToken cancellationToken);
}

/// <summary>
/// Publica o retira las fotos de un trabajo terminado según el permiso <b>vigente</b> (no el del evento, que puede llegar tarde): con permiso, cada foto y el título pasan por la
/// moderación (specs 031 y 032) antes de salir; sin permiso, se retiran. No registra textos ni direcciones (R-32).
/// </summary>
internal sealed class VisitPhotoPublication(VisitCloseStore store, IVisitPhotos photos, IContentModeration moderation, ITecnicosApi profiles) : IVisitPhotoPublication
{
    public const int MaxTitleLength = 120;

    public async Task<bool> SyncAsync(ObjectId visitId, CancellationToken cancellationToken)
    {
        var work = await store.FindWorkAsync(visitId, cancellationToken);
        if (work is not { Permission: true } || work.State != VisitCloseRules.Finished)
        {
            await profiles.RetractVisitPhotosAsync(visitId, cancellationToken);
            return true;
        }

        var user = work.TechnicianUserId;
        var verdict = await moderation.ModerateTextAsync(new TextModerationRequest(work.Description, ModerationContext.SolicitudDescripcion, user), cancellationToken);
        if (verdict.Decision is not (ModerationDecision.Approved or ModerationDecision.Rejected))
        {
            return false;
        }

        // Un texto rechazado no impide publicar las fotos: salen sin título.
        var title = verdict.Decision == ModerationDecision.Approved ? Title(work.Description) : null;
        var approved = new List<byte[]>();
        foreach (var photoId in work.PhotoIds)
        {
            var photo = await photos.ReadAsync(user, photoId, cancellationToken);
            if (photo is null)
            {
                continue;
            }

            var image = await moderation.ModerateImageAsync(new ImageModerationRequest(photo, "image/jpeg", ModerationContext.ImagenPublica, user), cancellationToken);
            if (image.Decision == ModerationDecision.Approved)
            {
                approved.Add(photo);
            }
            else if (image.Decision != ModerationDecision.Rejected)
            {
                return false;
            }
        }

        // La moderación termina antes de publicar la primera foto: un reintento no deja el trabajo a medias.
        var urls = new List<string>(approved.Count);
        foreach (var photo in approved)
        {
            urls.Add(await photos.PublishAsync(photo, visitId.ToString(), cancellationToken));
        }

        await profiles.SaveWorkPhotosAsync(work.TechnicianId, visitId, urls, title, work.FinishedAtUtc, cancellationToken);

        // El cliente pudo retirar el permiso mientras se publicaba.
        if (await store.FindWorkAsync(visitId, cancellationToken) is not { Permission: true })
        {
            await profiles.RetractVisitPhotosAsync(visitId, cancellationToken);
        }

        return true;
    }

    /// <summary>El título es lo que el técnico escribió en una línea, cortado en una palabra completa.</summary>
    internal static string Title(string description)
    {
        var line = string.Join(' ', description.Split(default(char[]), StringSplitOptions.RemoveEmptyEntries));
        if (line.Length <= MaxTitleLength)
        {
            return line;
        }

        var cut = line.AsSpan(0, MaxTitleLength).LastIndexOf(' ');
        return line[..(cut > 0 ? cut : MaxTitleLength - 1)] + "…";
    }
}
