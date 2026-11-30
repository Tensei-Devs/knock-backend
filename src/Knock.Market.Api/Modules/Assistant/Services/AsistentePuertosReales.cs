using Knock.Market.Api.Modules.Requests;
using Knock.Market.Api.Modules.Tecnicos;

namespace Knock.Market.Api.Modules.Assistant.Services;

/// <summary>
/// Puerto real de cuentas (spec 052, §8): consulta el contrato público de Tecnicos. Los servicios del asistente son singleton y los contratos de los otros módulos son por petición, así que cada
/// llamada abre su alcance. Si el contrato no está registrado se falla cerrado: nadie es técnico.
/// </summary>
internal sealed class AsistenteCuentasReal(IServiceScopeFactory scopes) : IAsistenteCuentas
{
    public async Task<bool> IsTechnicianAsync(string sub, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var api = scope.ServiceProvider.GetService<ITecnicosApi>();
        return api is not null && await api.HasProfileAsync(sub, cancellationToken);
    }
}

/// <summary>Puerto real de solicitudes (spec 052, R-21): participación y cierre desde el contrato público de Requests; sin él, el técnico no participa (403).</summary>
internal sealed class AsistenteSolicitudesReal(IServiceScopeFactory scopes) : ISolicitudesAsistente
{
    public async Task<RequestAccess> GetAccessAsync(string solicitudId, string sub, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var api = scope.ServiceProvider.GetService<IRequestsApi>();
        if (api is null)
        {
            return new RequestAccess(false, null);
        }

        var (participates, closedAtUtc) = await api.GetTechnicianAccessAsync(solicitudId, sub, cancellationToken);
        return new RequestAccess(participates, closedAtUtc);
    }

    public async Task<IReadOnlyDictionary<string, DateTime>> GetClosedAtAsync(IReadOnlyCollection<string> solicitudIds, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var api = scope.ServiceProvider.GetService<IRequestsApi>();
        return api is null ? new Dictionary<string, DateTime>() : await api.GetClosedAtAsync(solicitudIds, cancellationToken);
    }
}

/// <summary>
/// Puerto real de la referencia de mercado (spec 052, R-20): el rango es el percentil 25 al 75 que calcula Requests (spec 048). Las claves de oficio y de tipo de precio van en minúsculas, igual que se
/// guardan. Sin el contrato o sin cotizaciones suficientes no hay rango: nunca se inventa uno. Solo se registra con el asistente encendido.
/// </summary>
internal sealed class AsistenteReferenciaReal(IServiceScopeFactory scopes) : IReferenciaMercado
{
    public async Task<PriceRange?> GetRangeAsync(string oficio, string tipoTrabajo, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var api = scope.ServiceProvider.GetService<IRequestsApi>();
        if (api is null)
        {
            return null;
        }

        var range = await api.GetPriceRangeAsync(Fold(oficio), Fold(tipoTrabajo), cancellationToken);
        return range is { } found ? new PriceRange(found.P25, found.P75, found.Muestras, found.Origen) : null;
    }

    public async Task<long> GetVersionAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return scope.ServiceProvider.GetService<IRequestsApi>()?.PriceReferenceVersion ?? 0;
    }

    private static string Fold(string value) => string.Create(value.Length, value, static (target, source) =>
    {
        for (var i = 0; i < source.Length; i++)
        {
            target[i] = char.ToLowerInvariant(source[i]);
        }
    });
}
