using Knock.Market.Api.Modules.Media;
using Knock.Market.Api.Modules.Tecnicos.Data;
using MongoDB.Bson;

namespace Knock.Market.Api.Modules.Tecnicos.Services;

/// <summary>
/// Escritura de las fotos públicas de trabajos (spec 046, R-26 y R-44; spec 050, VIS-11): guarda las autorizadas y moderadas y retira las revocadas. Al retirar, primero dejan de
/// listarse, luego se borra la copia pública y al final el documento: si algo falla a la mitad, repetirlo termina el trabajo. El almacén de imágenes se resuelve solo cuando hay algo que borrar.
/// </summary>
internal sealed class WorkPhotoPublicationService(WorkPhotoStore store, TechnicianReadCache readCache, IServiceProvider services)
{
    public async Task SaveAsync(ObjectId technicianId, ObjectId visitId, IReadOnlyList<string> urls, string? title, DateTime finishedAtUtc, CancellationToken cancellationToken)
    {
        foreach (var url in urls)
        {
            await store.SaveAsync(technicianId, visitId, url, title, finishedAtUtc, cancellationToken);
        }

        readCache.Invalidate();
    }

    public Task RetractVisitAsync(ObjectId visitId, CancellationToken cancellationToken) => RetractAsync("visitaId", visitId, cancellationToken);

    public Task RetractTechnicianAsync(ObjectId technicianId, CancellationToken cancellationToken) => RetractAsync("tecnicoId", technicianId, cancellationToken);

    private async Task RetractAsync(string field, ObjectId value, CancellationToken cancellationToken)
    {
        var urls = await store.HideAsync(field, value, cancellationToken);
        readCache.Invalidate();
        if (urls.Count > 0)
        {
            var media = services.GetRequiredService<IMediaApi>();
            foreach (var url in urls)
            {
                if (Uri.TryCreate(url, UriKind.Absolute, out var address))
                {
                    await media.UnpublishJobPhotoAsync(address, cancellationToken);
                }
            }
        }

        await store.DeleteAsync(field, value, cancellationToken);
    }
}
