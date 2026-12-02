using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Base de las entregas que avisan al técnico con un texto fijo a <c>POST /api/v1/interno/avisos</c> de Mensajería (specs 064 y 051): token con <c>Services:Messaging:InternalKey</c>, <c>aud</c> <c>knock-notifications</c> y
/// el permiso del tipo de aviso. Viajan solo identificadores: el técnico (<c>tecnicoUsuarioId</c>) y la visita. Se marca entregado cuando Mensajería responde 202; el receptor es idempotente por <c>eventoId</c>. Un evento sin
/// esos datos se rechaza; sin dirección o sin clave queda para reintento.
/// </summary>
internal abstract class EntregaAvisoDeTecnico(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock, string eventType, string noticeType) : IEntregaDeBandeja
{
    public string Tipo => eventType;

    public Task<ResultadoDeEntrega> DeliverAsync(MensajeReservado mensaje, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        var data = mensaje.Datos;
        if (!data.Contains("visitaId") || !data.Contains("tecnicoUsuarioId"))
        {
            return Task.FromResult(ResultadoDeEntrega.Rechazado);
        }

        if (EntregaServicio.ReadBaseUri(configuration, EntregaOpinionModerada.MessagingBaseUrlConfigurationKey) is not { } baseUri
            || EntregaServicio.ReadKey(configuration, EntregaOpinionModerada.MessagingKeyConfigurationKey) is not { } key)
        {
            return Task.FromResult(ResultadoDeEntrega.Reintentable);
        }

        var body = new { eventoId = mensaje.Id, tipo = noticeType, destinatarioId = data["tecnicoUsuarioId"].AsString, rol = EntregaOpinionModerada.TechnicianRole, recurso = data["visitaId"].AsString };
        return EntregaServicio.PostAsync(
            clients,
            EntregaOpinionModerada.MessagingClientName,
            TimeSpan.FromSeconds(options.Value.TimeoutSeconds),
            new Uri(baseUri, EntregaOpinionModerada.MessagingPath),
            EntregaServicio.IssueToken(key, EntregaOpinionModerada.MessagingAudience, noticeType, clock),
            body,
            cancellationToken);
    }
}
