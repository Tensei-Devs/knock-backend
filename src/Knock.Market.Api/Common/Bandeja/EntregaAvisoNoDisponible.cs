using Knock.Contracts.Accounts;
using Microsoft.Extensions.Options;
using MongoDB.Bson;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>AvisoNoDisponible</c> (spec 039, ELI-04; spec 046, PRO-D01): el aviso de texto fijo <c>cuenta_no_disponible</c> o <c>tecnico_no_disponible</c> a la contraparte de una persona que se eliminó o dejó de ser técnica,
/// a <c>POST /api/v1/interno/avisos</c> de Mensajería (permiso del tipo). El <c>eventoId</c> es el resumen opaco de <c>AvisoNoDisponible.EventId</c>, el mismo que usa Mensajería para sus conversaciones: quien lo recibe de las dos fuentes lo ve una sola
/// vez. Sin nombre ni datos de la persona. 202 es entregado; 401, 403 y 422, rechazado; red, 5xx y 429, reintentable.
/// </summary>
internal sealed class EntregaAvisoNoDisponible(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock) : IEntregaDeBandeja
{
    public const string EventType = "AvisoNoDisponible";
    public const string AccountNotice = "cuenta_no_disponible";
    public const string TechnicianNotice = "tecnico_no_disponible";

    public string Tipo => EventType;

    /// <summary>El mensaje de bandeja del aviso a <paramref name="recipient"/> por la persona <paramref name="person"/>; el <c>_id</c> es determinista por la pareja.</summary>
    public static BsonDocument Document(string person, string recipient, string recipientRole, string notice, string resource, DateTime nowUtc) =>
        DocumentoDeBandeja.Nuevo(
            AvisoNoDisponible.EventId(person, recipient),
            EntregaAvisoNoDisponible.EventType,
            person,
            new BsonDocument { { "destinatarioId", recipient }, { "rol", recipientRole }, { "aviso", notice }, { "recurso", resource } },
            nowUtc);

    public Task<ResultadoDeEntrega> DeliverAsync(MensajeReservado mensaje, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        var data = mensaje.Datos;
        if (DatosDeAviso.Text(data, "aviso") is not (AccountNotice or TechnicianNotice) || DatosDeAviso.Text(data, "destinatarioId") is not { } recipient
            || DatosDeAviso.Text(data, "rol") is not { } role || DatosDeAviso.Text(data, "recurso") is not { } resource)
        {
            return Task.FromResult(ResultadoDeEntrega.Rechazado);
        }

        var notice = DatosDeAviso.Text(data, "aviso")!;
        var body = new { eventoId = mensaje.Id, tipo = notice, destinatarioId = recipient, rol = role, recurso = resource };
        return EntregaServicio.PostToMessagingAsync(clients, configuration, TimeSpan.FromSeconds(options.Value.TimeoutSeconds), clock, (EntregaOpinionModerada.MessagingPath, notice), body, cancellationToken);
    }
}
