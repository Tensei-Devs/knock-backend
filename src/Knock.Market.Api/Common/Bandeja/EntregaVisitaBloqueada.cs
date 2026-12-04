using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>VisitaBloqueada</c> (spec 022, R-08 y enmienda 2026-12-03; HU-038 CA3): primero abre el reporte de gravedad alta en Identidad (<c>POST /api/v1/interno/reportes-visita-bloqueada</c>, permiso
/// <c>visita-bloqueada</c>) y después avisa al cliente por Mensajería (<c>POST /api/v1/interno/avisos</c>, tipo <c>visita_bloqueada</c>). Solo queda entregado cuando los dos aceptan; ambos son idempotentes,
/// así que un reintento no duplica el reporte ni el aviso. Viajan solo identificadores.
/// </summary>
internal sealed class EntregaVisitaBloqueada(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock) : IEntregaDeBandeja
{
    public const string EventType = "VisitaBloqueada";
    public const string ReportPath = "api/v1/interno/reportes-visita-bloqueada";
    public const string ReportPermission = "visita-bloqueada";
    public const string NoticeType = "visita_bloqueada";

    public string Tipo => EventType;

    public async Task<ResultadoDeEntrega> DeliverAsync(MensajeReservado mensaje, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        var data = mensaje.Datos;
        if (!data.Contains("visitaId") || !data.Contains("clienteId") || !data.Contains("tecnicoUsuarioId"))
        {
            return ResultadoDeEntrega.Rechazado;
        }

        if (EntregaServicio.ReadBaseUri(configuration, EntregaReporteNoTerminado.BaseUrlConfigurationKey) is not { } identity
            || EntregaServicio.ReadKey(configuration, EntregaReporteNoTerminado.KeyConfigurationKey) is not { } identityKey
            || EntregaServicio.ReadBaseUri(configuration, EntregaOpinionModerada.MessagingBaseUrlConfigurationKey) is not { } messaging
            || EntregaServicio.ReadKey(configuration, EntregaOpinionModerada.MessagingKeyConfigurationKey) is not { } messagingKey)
        {
            return ResultadoDeEntrega.Reintentable;
        }

        var timeout = TimeSpan.FromSeconds(options.Value.TimeoutSeconds);
        var visit = data["visitaId"].AsString;
        var client = data["clienteId"].AsString;
        var report = new { eventoId = mensaje.Id, tipo = EventType, visitaId = visit, clienteId = client, tecnicoUsuarioId = data["tecnicoUsuarioId"].AsString };
        var opened = await EntregaServicio.PostAsync(
            clients,
            EntregaReporteNoTerminado.ClientName,
            timeout,
            new Uri(identity, ReportPath),
            EntregaServicio.IssueToken(identityKey, EntregaReporteNoTerminado.Audience, ReportPermission, clock),
            report,
            cancellationToken);
        if (opened != ResultadoDeEntrega.Aceptado)
        {
            return opened;
        }

        var notice = new { eventoId = mensaje.Id, tipo = NoticeType, destinatarioId = client, rol = "cliente", recurso = visit };
        return await EntregaServicio.PostAsync(
            clients,
            EntregaOpinionModerada.MessagingClientName,
            timeout,
            new Uri(messaging, EntregaOpinionModerada.MessagingPath),
            EntregaServicio.IssueToken(messagingKey, EntregaOpinionModerada.MessagingAudience, NoticeType, clock),
            notice,
            cancellationToken);
    }
}
