using Knock.Market.Api.Modules.Catalog.Data;
using Knock.Market.Api.Modules.Requests;
using MongoDB.Bson;

namespace Knock.Market.Api.Modules.Catalog.Services;

/// <summary>
/// Búsqueda con sesión (spec 043, enmienda 2026-12-01, BLQ-01): quita de la respuesta a los técnicos con un bloqueo en cualquier sentido con quien busca, con la proyección <c>bloqueos</c> que
/// publica <see cref="IRequestsApi"/>. Se aplica después de la caché compartida de la búsqueda, cuyas claves nunca llevan datos de la persona, y su resultado no se guarda.
/// </summary>
internal sealed class BusquedaBloqueos(BusquedaStore store, IRequestsApi? requests = null)
{
    public async Task<SearchResponse> FilterAsync(string? viewer, SearchResponse response, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (requests is null || string.IsNullOrWhiteSpace(viewer) || response.Items.Count == 0)
        {
            return response;
        }

        var ids = response.Items.Select(i => ObjectId.TryParse(i.Id, out var id) ? id : (ObjectId?)null).OfType<ObjectId>().Distinct().ToArray();
        var owners = await store.FindOwnersAsync(ids, cancellationToken);
        var blocked = await requests.BlockedWithAsync(viewer, owners.Values, cancellationToken);
        return blocked.Count == 0
            ? response
            : response with { Items = [.. response.Items.Where(i => !owners.TryGetValue(i.Id, out var owner) || !blocked.Contains(owner))] };
    }
}
