using Knock.Market.Api.Modules.Media;
using Knock.Market.Api.Modules.Requests.Domain;
using Microsoft.Extensions.Logging;

namespace Knock.Market.Api.Modules.Requests.Services;

/// <summary>
/// Fotos privadas del trabajo terminado (spec 050, R-28, y spec 032). Una sola clase de este módulo, <see cref="MediaVisitPhotos"/>, adapta <c>IMediaApi</c> (módulo de archivos)
/// a esta interfaz. <see cref="UnavailableVisitPhotos"/> falla cerrado y queda para quien registre el módulo sin archivos; las pruebas usan dobles.
/// </summary>
internal interface IVisitPhotos
{
    /// <summary>Verdadero solo si todas las fotos existen, son de <paramref name="ownerId"/> (el técnico) y están <c>listo</c>. No dice cuál condición falló.</summary>
    Task<bool> AreReadyForAsync(string ownerId, IReadOnlyList<string> photoIds, CancellationToken cancellationToken);

    /// <summary>La versión reducida y sin metadatos de una foto de trabajo del técnico, o <see langword="null"/> si ya no se puede leer.</summary>
    Task<byte[]?> ReadAsync(string ownerId, string photoId, CancellationToken cancellationToken) => Task.FromResult<byte[]?>(null);

    /// <summary>Publica la foto en el contenedor público; el mismo trabajo y los mismos bytes dan la misma dirección.</summary>
    Task<string> PublishAsync(byte[] photo, string visitId, CancellationToken cancellationToken) => throw new NotSupportedException("Publishing job photos is not available.");

    /// <summary>Enlaces de lectura de 5 minutos para quien ya fue autorizado a ver las fotos del trabajo.</summary>
    Task<IReadOnlyList<(string Url, DateTimeOffset ExpiresAt)>> CreateLinksAsync(IReadOnlyList<string> photoIds, string requesterSub, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<(string Url, DateTimeOffset ExpiresAt)>>([]);
}

/// <summary>Sin módulo de archivos todavía: ninguna foto es válida, así que ninguna visita se termina. Cierra el paso en lugar de aceptar fotos que nadie confirmó.</summary>
internal sealed class UnavailableVisitPhotos : IVisitPhotos
{
    public Task<bool> AreReadyForAsync(string ownerId, IReadOnlyList<string> photoIds, CancellationToken cancellationToken) => Task.FromResult(false);
}

/// <summary>Adaptador de <see cref="IVisitPhotos"/> sobre <see cref="IMediaApi"/> (spec 032); la comprobación es la de <see cref="MediaPhotoCheck"/>.</summary>
internal sealed class MediaVisitPhotos(IMediaApi media, ILogger<MediaVisitPhotos> logger) : IVisitPhotos
{
    public Task<bool> AreReadyForAsync(string ownerId, IReadOnlyList<string> photoIds, CancellationToken cancellationToken) =>
        MediaPhotoCheck.AreReadyAsync(media, logger, PhotoUses.Job, ownerId, photoIds, cancellationToken);

    public Task<byte[]?> ReadAsync(string ownerId, string photoId, CancellationToken cancellationToken) =>
        PhotoIds.TryParse(photoId, out var fileId) ? media.ReadReducedPhotoAsync(fileId, ownerId, PhotoUses.Job, cancellationToken) : Task.FromResult<byte[]?>(null);

    public async Task<string> PublishAsync(byte[] photo, string visitId, CancellationToken cancellationToken) =>
        (await media.PublishJobPhotoAsync(photo, visitId, cancellationToken)).AbsoluteUri;

    public async Task<IReadOnlyList<(string Url, DateTimeOffset ExpiresAt)>> CreateLinksAsync(IReadOnlyList<string> photoIds, string requesterSub, CancellationToken cancellationToken)
    {
        var files = photoIds.Select(id => PhotoIds.TryParse(id, out var fileId) ? fileId : Guid.Empty).Where(id => id != Guid.Empty).ToList();
        var links = await media.CreateReadLinksAsync(files, PhotoUses.Job, requesterSub, cancellationToken);
        return [.. links.Select(link => (link.Url.AbsoluteUri, link.ExpiresAt))];
    }
}
