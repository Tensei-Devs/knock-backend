using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>OpinionCreada</c> (spec 051, AVI-01 a AVI-03) a <c>POST /api/v1/interno/avisos</c> de Mensajería: aviso de texto fijo <c>opinion_nueva</c> al técnico de la opinión (token con
/// <c>Services:Messaging:InternalKey</c>, <c>aud</c> <c>knock-notifications</c>, permiso <c>opinion_nueva</c>). Viajan solo identificadores (el técnico y la visita): nunca la calificación, el texto,
/// las fotos ni el nombre de quien escribió la opinión, y el cliente no recibe ningún aviso. Se marca entregado cuando Mensajería responde 202; el receptor es idempotente por <c>eventoId</c>, así que
/// reintentar es seguro. Un evento sin técnico con cuenta (anterior a esta enmienda) se rechaza sin avisar. Sin dirección o sin clave queda para reintento.
/// </summary>
internal sealed class EntregaOpinionNueva(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock) : IEntregaDeBandeja
{
    public const string EventType = "OpinionCreada";
    public const string NoticeType = "opinion_nueva";

    public string Tipo => EventType;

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

        var body = new { eventoId = mensaje.Id, tipo = NoticeType, destinatarioId = data["tecnicoUsuarioId"].AsString, rol = EntregaOpinionModerada.TechnicianRole, recurso = data["visitaId"].AsString };
        return EntregaServicio.PostAsync(
            clients,
            EntregaOpinionModerada.MessagingClientName,
            TimeSpan.FromSeconds(options.Value.TimeoutSeconds),
            new Uri(baseUri, EntregaOpinionModerada.MessagingPath),
            EntregaServicio.IssueToken(key, EntregaOpinionModerada.MessagingAudience, NoticeType, clock),
            body,
            cancellationToken);
    }
}
