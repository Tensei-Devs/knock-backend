using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>TecnicoEliminado</c> (spec 046, PRO-D01) a Identidad (<c>POST /api/v1/interno/tecnicos-eliminados</c>, que deja <c>esTecnico</c> en falso) y después a Mensajería
/// (<c>POST /api/v1/interno/tecnicos/{usuarioId}/eliminado</c>, que cierra sus conversaciones como técnico). Los dos receptores son idempotentes: si el segundo falla, el mensaje se reintenta completo. Viaja solo el
/// <c>sub</c> de la cuenta; los tokens de servicio llevan el permiso <c>tecnico-eliminado</c> y, el de Mensajería, el claim <c>usuarioId</c>. Nunca registra la carga ni el token.
/// </summary>
internal sealed class EntregaTecnicoEliminado(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock) : IEntregaDeBandeja
{
    public const string ClientName = "bandeja-identidad-tecnicos";
    public const string EventType = "TecnicoEliminado";
    public const string IdentityPath = "api/v1/interno/tecnicos-eliminados";
    public const string Permission = "tecnico-eliminado";

    public string Tipo => EventType;

    public async Task<ResultadoDeEntrega> DeliverAsync(MensajeReservado mensaje, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        if (!mensaje.Datos.Contains("usuarioId"))
        {
            return ResultadoDeEntrega.Rechazado;
        }

        var person = mensaje.Datos["usuarioId"].AsString;
        var timeout = TimeSpan.FromSeconds(options.Value.TimeoutSeconds);
        if (EntregaServicio.ReadBaseUri(configuration, EntregaReporteNoTerminado.BaseUrlConfigurationKey) is not { } identityUri
            || EntregaServicio.ReadKey(configuration, EntregaReporteNoTerminado.KeyConfigurationKey) is not { } identityKey
            || EntregaServicio.ReadBaseUri(configuration, EntregaOpinionModerada.MessagingBaseUrlConfigurationKey) is not { } messagingUri
            || EntregaServicio.ReadKey(configuration, EntregaOpinionModerada.MessagingKeyConfigurationKey) is not { } messagingKey)
        {
            return ResultadoDeEntrega.Reintentable;
        }

        var toIdentity = await EntregaServicio.PostAsync(
            clients,
            ClientName,
            timeout,
            new Uri(identityUri, IdentityPath),
            EntregaServicio.IssueToken(identityKey, EntregaReporteNoTerminado.Audience, Permission, clock),
            new { eventoId = mensaje.Id, tipo = EventType, usuarioId = person },
            cancellationToken);
        if (toIdentity != ResultadoDeEntrega.Aceptado)
        {
            return toIdentity;
        }

        return await EntregaServicio.PostAsync(
            clients,
            EntregaOpinionModerada.MessagingClientName,
            timeout,
            new Uri(messagingUri, $"api/v1/interno/tecnicos/{Uri.EscapeDataString(person)}/eliminado"),
            EntregaServicio.IssueToken(messagingKey, EntregaOpinionModerada.MessagingAudience, Permission, clock, new Dictionary<string, string> { ["usuarioId"] = person }),
            new { },
            cancellationToken);
    }
}
