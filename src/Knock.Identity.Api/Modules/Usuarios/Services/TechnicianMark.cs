using Knock.Identity.Api.Modules.Usuarios.Data;

namespace Knock.Identity.Api.Modules.Usuarios.Services;

/// <summary>Lo que comparten los consumidores de <c>TecnicoRegistrado</c> y <c>TecnicoEliminado</c> (spec 046, R-39 y PRO-D01): poner o quitar <c>usuarios.esTecnico</c> y borrar el perfil de la caché. Idempotente.</summary>
internal static class TechnicianMark
{
    public static async Task ApplyAsync(ITechnicianMarkStore store, ProfileCacheInvalidator cache, TimeProvider clock, string sub, bool marked, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await (marked ? store.MarkTechnicianAsync(sub, now, cancellationToken) : store.UnmarkTechnicianAsync(sub, now, cancellationToken));
        _ = await cache.TryForgetAsync(sub, cancellationToken);
    }
}
