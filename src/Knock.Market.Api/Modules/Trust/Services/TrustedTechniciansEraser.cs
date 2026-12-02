using Knock.Market.Api.Modules.Requests.Services;
using Knock.Market.Api.Modules.Trust.Data;

namespace Knock.Market.Api.Modules.Trust.Services;

/// <summary>Borra los técnicos de confianza de una cuenta eliminada (spec 039, R-25).</summary>
internal sealed class TrustedTechniciansEraser(TrustStore store) : ITrustedTechniciansEraser
{
    public Task EraseAsync(string sub, CancellationToken cancellationToken) => store.RemoveAllAsync(sub, cancellationToken);

    public Task<bool> HasAnyAsync(string sub, CancellationToken cancellationToken) => store.HasAnyAsync(sub, cancellationToken);
}
