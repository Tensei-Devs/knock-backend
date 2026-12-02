using System.Collections.Frozen;
using Knock.Hosting.Procesos;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// La forma de un evento nuevo de la bandeja de salida (<c>outbox</c>) de Mercado, la misma para todos los que la escriben (spec 054, R-02 y enmienda 2026-11-29). Un tipo con entrega registrada se
/// escribe <c>pendiente</c> para el despachador; un tipo de <see cref="TiposSinDestino"/> se escribe ya <c>sin_destino</c>, que es terminal: no lleva <c>programadaPara</c> ni <c>reservadaHasta</c>,
/// la reserva no lo toma y solo sale de la base por la limpieza a los 14 días.
/// </summary>
internal static class DocumentoDeBandeja
{
    public const string Pendiente = "pendiente";

    /// <summary>
    /// Los tipos que escribe Mercado sin ninguna entrega de la bandeja que los atienda (lista cerrada de la spec 054, enmienda 2026-11-29). Un tipo está aquí o tiene entrega registrada, nunca las
    /// dos ni ninguna; no se agregan por configuración. Cuando una spec defina el consumo de uno, esa spec lo quita de aquí y registra su entrega.
    /// </summary>
    public static FrozenSet<string> TiposSinDestino { get; } = FrozenSet.Create(
        StringComparer.Ordinal,
        "SolicitudCreada",
        "CotizacionRechazada",
        "CotizacionRetirada",
        "VisitaConfirmada",
        "VisitaEnCurso",
        "VisitaBloqueada",
        "VisitaCerrada",
        "AvisoConfianzaPreparado",
        "PermisoFotosCambiado",
        "OpinionRespondida",
        "PeriodoDeOpinionCerrado");

    /// <summary>El documento que se inserta, en la misma transacción que el cambio de negocio y con el <c>_id</c> determinista del que escribe.</summary>
    public static BsonDocument Nuevo(string id, string tipo, string agregadoId, BsonDocument datos, DateTime creadoEn)
    {
        ArgumentNullException.ThrowIfNull(tipo);
        var document = new BsonDocument
        {
            { "_id", id },
            { "tipo", tipo },
            { "agregadoId", agregadoId },
            { "datos", datos },
            { "estado", TiposSinDestino.Contains(tipo) ? ProcesosMetrics.SinDestino : Pendiente },
            { "intentos", 0 },
            { "creadoEn", creadoEn },
        };
        if (TiposSinDestino.Contains(tipo))
        {
            document.Add("actualizadoEn", creadoEn);
            document.Add(LimpiezaDeProcesos.Field, LimpiezaDeProcesos.LimpiarEn(creadoEn, failed: false));
        }

        return document;
    }

    /// <summary>Escribe el mensaje una sola vez: si ya existe el mismo <c>_id</c> no hace nada (reintentar la operación no duplica) y cuenta el evento si es <c>sin_destino</c>.</summary>
    public static async Task InsertarUnaVezAsync(IMongoCollection<BsonDocument> outbox, BsonDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        ArgumentNullException.ThrowIfNull(document);
        try
        {
            await outbox.InsertOneAsync(document, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // Ya estaba escrito: su _id es determinista.
        }

        Escrito(document["tipo"].AsString);
    }

    /// <summary>Se llama después de insertar: un evento <c>sin_destino</c> suma 1 en <c>knock.procesos.sin_destino</c> con el proceso y el tipo, nunca el identificador ni la carga (CA-32).</summary>
    public static void Escrito(string tipo)
    {
        if (TiposSinDestino.Contains(tipo))
        {
            ProcesosMetrics.RecordNoDestination(ProcesosMetrics.Outbox, tipo);
        }
    }
}
