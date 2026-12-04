using Knock.Market.Api.Modules.Tecnicos.Data;

using MongoDB.Bson;

namespace Knock.Market.Api.Modules.Tecnicos.Services;

internal sealed class TecnicosApi(ITechnicianProfileStore store, TechnicianAccountStore accountStore, WorkPhotoPublicationService workPhotos) : ITecnicosApi
{
    public string ModuleName => TecnicosModuleExtensions.ModuleKey;

    public Task<bool> HasProfileAsync(string userId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(userId);
        return store.ExistsAsync(userId, cancellationToken);
    }

    public Task<string?> ExportProfileJsonAsync(string accountSub, CancellationToken cancellationToken) => accountStore.ExportProfileJsonAsync(accountSub, cancellationToken);

    public async Task AnonymizeProfileAsync(string accountSub, CancellationToken cancellationToken)
    {
        await RetractAllPhotosAsync(accountSub, cancellationToken);
        await accountStore.AnonymizeProfileAsync(accountSub, cancellationToken);
    }

    public Task<bool> HasPersonalDataAsync(string accountSub, CancellationToken cancellationToken) => accountStore.HasPersonalDataAsync(accountSub, cancellationToken);

    public Task<string?> FindProfileIdAsync(string accountSub, CancellationToken cancellationToken) => accountStore.FindProfileIdAsync(accountSub, cancellationToken);

    public async Task RemoveProfileAsync(string accountSub, CancellationToken cancellationToken)
    {
        await RetractAllPhotosAsync(accountSub, cancellationToken);
        await accountStore.RemoveProfileAsync(accountSub, cancellationToken);
    }

    public Task SaveWorkPhotosAsync(ObjectId technicianId, ObjectId visitId, IReadOnlyList<string> urls, string? title, DateTime finishedAtUtc, CancellationToken cancellationToken) =>
        workPhotos.SaveAsync(technicianId, visitId, urls, title, finishedAtUtc, cancellationToken);

    public Task RetractVisitPhotosAsync(ObjectId visitId, CancellationToken cancellationToken) => workPhotos.RetractVisitAsync(visitId, cancellationToken);

    // Los documentos solos no bastan: las copias públicas también se borran.
    private async Task RetractAllPhotosAsync(string accountSub, CancellationToken cancellationToken)
    {
        if (await accountStore.FindProfileIdAsync(accountSub, cancellationToken) is { } id)
        {
            await workPhotos.RetractTechnicianAsync(ObjectId.Parse(id), cancellationToken);
        }
    }
}
