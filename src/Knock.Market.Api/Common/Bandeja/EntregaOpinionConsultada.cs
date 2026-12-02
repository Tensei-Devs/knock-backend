using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>OpinionConsultada</c> (spec 061, OPI-02) a <c>POST /api/v1/interno/opiniones-moderadas</c> de Identidad (token con <c>Security:InternalTokens:MarketKey</c>, <c>aud</c> <c>knock-identity</c>, permiso
/// <c>opinion-moderada</c>): la auditoría <c>opinion_consultada</c> del panel, con quién abrió el detalle de qué opinión. Viajan solo identificadores: nunca el texto, la calificación, las fotos ni el motivo.
/// No hay aviso a nadie. Se marca entregado cuando Identidad responde 202; el receptor es idempotente por <c>eventoId</c>, así que reintentar es seguro. Sin dirección o sin clave queda para reintento.
/// </summary>
internal sealed class EntregaOpinionConsultada(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock) : IEntregaDeBandeja
{
    public const string EventType = "OpinionConsultada";

    public string Tipo => EventType;

    public Task<ResultadoDeEntrega> DeliverAsync(MensajeReservado mensaje, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        var data = mensaje.Datos;
        if (!data.Contains("opinionId") || !data.Contains("tecnicoId") || !data.Contains("accion") || !data.Contains("porId"))
        {
            return Task.FromResult(ResultadoDeEntrega.Rechazado);
        }

        if (EntregaServicio.ReadBaseUri(configuration, EntregaOpinionModerada.IdentityBaseUrlConfigurationKey) is not { } baseUri
            || EntregaServicio.ReadKey(configuration, EntregaOpinionModerada.IdentityKeyConfigurationKey) is not { } key)
        {
            return Task.FromResult(ResultadoDeEntrega.Reintentable);
        }

        var body = new { eventoId = mensaje.Id, tipo = EventType, opinionId = data["opinionId"].AsString, tecnicoId = data["tecnicoId"].AsString, accion = data["accion"].AsString, porId = data["porId"].AsString };
        return EntregaServicio.PostAsync(
            clients,
            EntregaOpinionModerada.IdentityClientName,
            TimeSpan.FromSeconds(options.Value.TimeoutSeconds),
            new Uri(baseUri, EntregaOpinionModerada.IdentityPath),
            EntregaServicio.IssueToken(key, EntregaOpinionModerada.IdentityAudience, EntregaOpinionModerada.IdentityPermission, clock),
            body,
            cancellationToken);
    }
}
