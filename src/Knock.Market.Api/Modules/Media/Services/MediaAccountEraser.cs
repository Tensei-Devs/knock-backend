using Knock.Market.Api.Common.Accounts;
using Knock.Market.Api.Modules.Media.Data;
using Knock.Market.Api.Modules.Media.Domain;

namespace Knock.Market.Api.Modules.Media.Services;

/// <summary>
/// Archivos de una cuenta eliminada (enmiendas del 2026-11-29 de las specs 058 y 032): las fotos privadas (cuarentena, original, reducida y registro) y las imágenes públicas que publicó.
/// Primero se borran los blobs y después el registro: si el almacenamiento falla, el registro queda y el borrado se repite. Una imagen pública que otra cuenta también publicó se conserva.
/// No hay nada que disociar: no queda ningún registro con el identificador de la persona.
/// </summary>
internal sealed class MediaAccountEraser(IMediaFileStore files, Func<IMediaBlobStore> blobStore, ISubidasImagenStore uploads, Func<IAlmacenBlob> imageStore) : IAccountEraser
{
    private const int _batch = 100;

    public async Task EraseAsync(string sub, CancellationToken cancellationToken)
    {
        await ErasePrivateAsync(sub, cancellationToken);
        await ErasePublicAsync(sub, cancellationToken);
    }

    public async Task<bool> HasDataAsync(string sub, CancellationToken cancellationToken) =>
        (await files.ListByOwnerAsync(sub, 1, cancellationToken)).Count > 0 || (await uploads.ListByOwnerAsync(sub, 1, cancellationToken)).Count > 0;

    public Task DissociateAsync(string sub, string pseudonym, CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task ErasePrivateAsync(string sub, CancellationToken cancellationToken)
    {
        IReadOnlyList<MediaFile> batch;
        do
        {
            batch = await files.ListByOwnerAsync(sub, _batch, cancellationToken);
            foreach (var file in batch)
            {
                await blobStore().DeleteQuarantineAsync(file.QuarantineBlob, cancellationToken);
                // Los nombres finales se calculan si faltan: una confirmación a medias pudo subirlos sin llegar a guardarlos en el registro.
                await blobStore().DeleteFileAsync(file.OriginalBlob ?? $"{file.BlobKey}/original.jpg", cancellationToken);
                await blobStore().DeleteFileAsync(file.ReducedBlob ?? $"{file.BlobKey}/reducida.jpg", cancellationToken);
                await files.DeleteAsync(file.Id, cancellationToken);
            }
        }
        while (batch.Count > 0);
    }

    private async Task ErasePublicAsync(string sub, CancellationToken cancellationToken)
    {
        IReadOnlyList<SubidaImagen> batch;
        do
        {
            batch = await uploads.ListByOwnerAsync(sub, _batch, cancellationToken);
            foreach (var upload in batch)
            {
                await imageStore().BorrarCuarentenaAsync(upload.ClaveBlob, cancellationToken);
                if (upload.Url is { } url && !await uploads.UrlUsadaPorOtrosAsync(url, sub, cancellationToken))
                {
                    await imageStore().BorrarPublicadaAsync(PublicPath(url), cancellationToken);
                }

                await uploads.DeleteAsync(upload.Id, cancellationToken);
            }
        }
        while (batch.Count > 0);
    }

    /// <summary>La ruta dentro del contenedor público: los dos últimos segmentos de la dirección, <c>{proposito}/{huella}.jpg</c>.</summary>
    private static string PublicPath(string url)
    {
        var segments = new Uri(url).AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 2 ? $"{segments[^2]}/{segments[^1]}" : throw new InvalidOperationException("The stored image address has no purpose folder.");
    }
}
