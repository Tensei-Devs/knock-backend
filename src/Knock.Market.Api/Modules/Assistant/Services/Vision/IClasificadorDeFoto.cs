using Knock.Market.Api.Modules.Assistant.Data;

namespace Knock.Market.Api.Modules.Assistant.Services.Vision;

/// <summary>Etiqueta visual de un modelo preentrenado con su confianza (0 a 1).</summary>
internal sealed record EtiquetaDeFoto(string Etiqueta, double Confianza);

/// <summary>
/// Puerto de clasificación de una foto (spec 067, R-05 y R-15): aísla al proveedor. Recibe solo los bytes JPEG sin metadatos y devuelve etiquetas nulas cuando no hubo una respuesta válida
/// (tiempo agotado, 4xx, 5xx, cuerpo ilegible o cortacircuito abierto); nunca lanza por un fallo del proveedor. Antes de reintentar, reserva otra llamada dentro del tiempo disponible.
/// </summary>
internal interface IClasificadorDeFoto
{
    Task<(IReadOnlyList<EtiquetaDeFoto>? Labels, ReservaDeSugerencia? RetryDenied)> ClasificarAsync(
        ReadOnlyMemory<byte> jpeg, Func<CancellationToken, Task<ReservaDeSugerencia>> reserveRetry, CancellationToken cancellationToken);
}
