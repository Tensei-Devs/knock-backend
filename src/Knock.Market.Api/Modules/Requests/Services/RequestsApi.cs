using Knock.Market.Api.Modules.Requests.Data;

namespace Knock.Market.Api.Modules.Requests.Services;

internal sealed class RequestsApi(TechnicianAccessStore access, IBlockLookup blocks, MarketReferenceService reference) : IRequestsApi
{
    public string ModuleName => RequestsModuleExtensions.ModuleKey;

    public bool CanArrive(string state, string modality, string day, bool blocked, bool codeUsed, DateTime? expiresAtUtc, DateTime nowUtc) =>
        Domain.VisitRules.CanArrive(new Domain.VisitState(state, modality, day, blocked, codeUsed, expiresAtUtc), nowUtc);

    public Task<(bool Participates, DateTime? ClosedAtUtc)> GetTechnicianAccessAsync(string solicitudId, string userId, CancellationToken cancellationToken) =>
        access.GetAsync(solicitudId, userId, cancellationToken);

    public Task<IReadOnlyDictionary<string, DateTime>> GetClosedAtAsync(IReadOnlyCollection<string> solicitudIds, CancellationToken cancellationToken) =>
        access.GetClosedAtAsync(solicitudIds, cancellationToken);

    public Task<IReadOnlySet<string>> BlockedWithAsync(string person, IEnumerable<string> others, CancellationToken cancellationToken) =>
        blocks.BlockedWithAsync(person, others, cancellationToken);

    public async Task<(string Origen, int P25, int P75, int Muestras)?> GetPriceRangeAsync(string oficio, string? tipoTrabajo, CancellationToken cancellationToken)
    {
        var (summary, samples) = await reference.ComputeAsync(oficio, tipoTrabajo, cancellationToken);
        return summary is { P25: { } low, P75: { } high } ? (summary.Origen, low, high, samples) : null;
    }

    public long PriceReferenceVersion => reference.Version;
}
