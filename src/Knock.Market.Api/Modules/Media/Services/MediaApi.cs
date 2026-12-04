using System.Security.Cryptography;
using System.Text;
using Knock.Market.Api.Modules.Media.Data;
using Knock.Market.Api.Modules.Media.Domain;
using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Modules.Media.Services;

/// <summary>Public module facade over the internal media service and the private read links.</summary>
internal sealed class MediaApi(MediaService media, IEnlacesPrivados links, IOptions<MediaOptions> options, IServiceProvider? services = null) : IMediaApi
{
    // El almacén público y la dirección base se resuelven al usarlos: quien solo lee archivos privados no los necesita configurados.
    public async Task<Uri> PublishJobPhotoAsync(ReadOnlyMemory<byte> reducedJpeg, string scope, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(scope);
        var provider = services ?? throw new InvalidOperationException("The public image store is not available.");
        var bytes = reducedJpeg.ToArray();
        var hash = Convert.ToHexStringLower(SHA256.HashData([.. Encoding.UTF8.GetBytes(scope + "|"), .. bytes]));
        var address = provider.GetRequiredService<ImagenPublicaUrl>().Build(PropositoImagen.Trabajo, hash);

        // Falso significa que ya estaba publicada con ese nombre: repetir no la duplica.
        await provider.GetRequiredService<IAlmacenBlob>().PublicarRevocableAsync(PublicPath(hash), bytes, cancellationToken);
        return address.Url;
    }

    public async Task UnpublishJobPhotoAsync(Uri url, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        var provider = services ?? throw new InvalidOperationException("The public image store is not available.");
        if (provider.GetRequiredService<ImagenPublicaUrl>().TryParse(url.AbsoluteUri, out var image) && image is { Proposito: PropositoImagen.Trabajo })
        {
            await provider.GetRequiredService<IAlmacenBlob>().BorrarPublicadaAsync(PublicPath(image.Huella), cancellationToken);
        }
    }

    private static string PublicPath(string hash) => $"{PropositoImagen.Trabajo.ToContractValue()}/{hash}.jpg";

    public Task<bool> IsReadyAndOwnedByAsync(Guid fileId, string ownerId, CancellationToken cancellationToken) =>
        media.IsReadyAndOwnedByAsync(fileId, ownerId, cancellationToken);

    public Task<bool> IsReadyOwnedAndUsedForAsync(Guid fileId, string ownerId, string use, CancellationToken cancellationToken) =>
        MediaRules.ParseUsage(use) is { } usage and not MediaUsage.Profile
            ? media.IsReadyOwnedAndUsedForAsync(fileId, ownerId, usage, cancellationToken)
            : Task.FromResult(false);

    public Task<byte[]?> ReadReducedPhotoAsync(Guid fileId, string ownerId, string use, CancellationToken cancellationToken) =>
        MediaRules.ParseUsage(use) is { } usage and not MediaUsage.Profile
            ? media.ReadReducedAsync(fileId, ownerId, usage, cancellationToken)
            : Task.FromResult<byte[]?>(null);

    public async Task<IReadOnlyList<(Guid FileId, Uri Url, DateTimeOffset ExpiresAt)>> CreateReadLinksAsync(IReadOnlyList<Guid> fileIds, string use, string requesterSub, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fileIds);
        ArgumentException.ThrowIfNullOrEmpty(requesterSub);
        var usage = MediaRules.ParseUsage(use);
        var reason = usage switch
        {
            MediaUsage.Request => MotivoAcceso.FotoSolicitud,
            MediaUsage.Job => MotivoAcceso.FotoTrabajo,
            _ => throw new ArgumentOutOfRangeException(nameof(use)),
        };
        var result = new List<(Guid FileId, Uri Url, DateTimeOffset ExpiresAt)>(fileIds.Count);
        foreach (var fileId in fileIds)
        {
            var file = await media.FindReadableAsync(fileId, usage.Value, cancellationToken);
            if (file is null)
            {
                continue;
            }

            var link = await links.CrearLecturaAsync(new BlobPrivado(options.Value.FilesContainer, file.ReducedBlob!), reason, requesterSub, cancellationToken);
            result.Add((file.Id, link.Url, link.VenceEn));
        }

        return result;
    }
}
