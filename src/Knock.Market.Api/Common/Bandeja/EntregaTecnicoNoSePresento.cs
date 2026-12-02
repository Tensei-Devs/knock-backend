using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>TecnicoNoSePresento</c> (spec 064, R-07, R-08 y D-01): aviso de texto fijo <c>tecnico_no_se_presento</c> al técnico de la visita (permiso <c>tecnico_no_se_presento</c>). Viajan solo identificadores (el técnico y la
/// visita): ni nombre ni datos del cliente. Ver <see cref="EntregaAvisoDeTecnico"/>.
/// </summary>
internal sealed class EntregaTecnicoNoSePresento(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock)
    : EntregaAvisoDeTecnico(clients, configuration, options, clock, EventType, NoticeType)
{
    public const string EventType = "TecnicoNoSePresento";
    public const string NoticeType = "tecnico_no_se_presento";
}
