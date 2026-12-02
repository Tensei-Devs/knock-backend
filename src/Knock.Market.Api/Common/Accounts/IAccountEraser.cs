namespace Knock.Market.Api.Common.Accounts;

/// <summary>
/// Lo que cada módulo de Mercado hace con sus datos cuando se elimina una cuenta (spec 039, R-25, y enmiendas del 2026-11-29 de las specs 020, 024, 032, 051 y 058). Cada módulo
/// implementa solo sus colecciones; las dos operaciones son idempotentes y lanzan si no pudieron terminar, para que se repitan.
/// </summary>
internal interface IAccountEraser
{
    /// <summary>Al ejecutarse la eliminación: borra lo que no tiene motivo para conservarse.</summary>
    Task EraseAsync(string sub, CancellationToken cancellationToken);

    /// <summary>Si todavía queda algo de la persona que <see cref="EraseAsync"/> debía borrar (archivos, texto, registros): lo que consulta la verificación de la eliminación (spec 039, ELI-02). No cambia nada.</summary>
    Task<bool> HasDataAsync(string sub, CancellationToken cancellationToken);

    /// <summary>
    /// Cumplido el plazo de conservación: sustituye el identificador de la persona por <paramref name="pseudonym"/> en el historial que queda y quita su texto libre.
    /// </summary>
    Task DissociateAsync(string sub, string pseudonym, CancellationToken cancellationToken);
}
