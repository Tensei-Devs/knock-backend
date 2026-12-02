using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>OpinionCreada</c> (spec 051, AVI-01 a AVI-03): aviso de texto fijo <c>opinion_nueva</c> al técnico de la opinión (permiso <c>opinion_nueva</c>). Viajan solo identificadores (el técnico y la visita): nunca la
/// calificación, el texto, las fotos ni el nombre de quien escribió la opinión, y el cliente no recibe ningún aviso. Un evento anterior a esta enmienda, sin técnico con cuenta, se rechaza sin avisar. Ver
/// <see cref="EntregaAvisoDeTecnico"/>.
/// </summary>
internal sealed class EntregaOpinionNueva(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock)
    : EntregaAvisoDeTecnico(clients, configuration, options, clock, EventType, NoticeType)
{
    public const string EventType = "OpinionCreada";
    public const string NoticeType = "opinion_nueva";
}
