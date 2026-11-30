using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Common.Bandeja;

/// <summary>
/// Entrega <c>TecnicoRegistrado</c> (spec 046, R-39) a <c>POST /api/v1/interno/tecnicos-registrados</c> de Identidad, que marca <c>usuarios.esTecnico</c>. Va por HTTP privado con token de servicio HS256 firmado con
/// <c>Security:InternalTokens:MarketKey</c> (<c>iss</c> <c>knock-market</c>, <c>aud</c> <c>knock-identity</c>, permiso <c>tecnico-registrado</c>, 1 minuto). Viaja solo el <c>sub</c> de la cuenta. 202 es entregado; 401, 403 y 422,
/// rechazado; red, 5xx y 429, reintentable; el receptor es idempotente, así que reintentar es seguro. Sin dirección o sin clave el mensaje queda para reintento. Nunca registra la carga ni el token.
/// </summary>
internal sealed class EntregaTecnicoRegistrado(IHttpClientFactory clients, IConfiguration configuration, IOptions<BandejaOptions> options, TimeProvider clock) : IEntregaDeBandeja
{
    public const string ClientName = "bandeja-identidad-tecnicos";
    public const string EventType = "TecnicoRegistrado";
    public const string Path = "api/v1/interno/tecnicos-registrados";
    public const string Permission = "tecnico-registrado";

    public string Tipo => EventType;

    public async Task<ResultadoDeEntrega> DeliverAsync(MensajeReservado mensaje, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        if (!mensaje.Datos.Contains("usuarioId"))
        {
            return ResultadoDeEntrega.Rechazado;
        }

        if (EntregaServicio.ReadBaseUri(configuration, EntregaReporteNoTerminado.BaseUrlConfigurationKey) is not { } baseUri
            || EntregaServicio.ReadKey(configuration, EntregaReporteNoTerminado.KeyConfigurationKey) is not { } key)
        {
            return ResultadoDeEntrega.Reintentable;
        }

        var body = new { eventoId = mensaje.Id, tipo = EventType, usuarioId = mensaje.Datos["usuarioId"].AsString };
        return await EntregaServicio.PostAsync(
            clients,
            ClientName,
            TimeSpan.FromSeconds(options.Value.TimeoutSeconds),
            new Uri(baseUri, Path),
            EntregaServicio.IssueToken(key, EntregaReporteNoTerminado.Audience, Permission, clock),
            body,
            cancellationToken);
    }
}
