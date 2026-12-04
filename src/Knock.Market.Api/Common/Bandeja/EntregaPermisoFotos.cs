using Knock.Market.Api.Modules.Requests.Services;
using MongoDB.Bson;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>PermisoFotosCambiado</c> (spec 050, VIS-11): publica o retira las fotos del trabajo según el permiso vigente. No llama a otro servicio; si la moderación o el almacén
/// no responden, el despachador reintenta.
/// </summary>
internal sealed class EntregaPermisoFotos(IVisitPhotoPublication publication) : IEntregaDeBandeja
{
    public const string EventType = "PermisoFotosCambiado";

    public string Tipo => EventType;

    public async Task<ResultadoDeEntrega> DeliverAsync(MensajeReservado mensaje, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        if (!ObjectId.TryParse(mensaje.Datos.GetValue("visitaId", string.Empty).AsString, out var visitId))
        {
            return ResultadoDeEntrega.Rechazado;
        }

        return await publication.SyncAsync(visitId, cancellationToken) ? ResultadoDeEntrega.Aceptado : ResultadoDeEntrega.Reintentable;
    }
}
