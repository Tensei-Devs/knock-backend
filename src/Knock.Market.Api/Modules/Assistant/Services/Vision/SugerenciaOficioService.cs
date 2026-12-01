using System.Diagnostics;
using System.Diagnostics.Metrics;
using Azure;
using Azure.Identity;
using Knock.Market.Api.Modules.Assistant.Data;
using Knock.Market.Api.Modules.Assistant.Dtos;
using Knock.Market.Api.Modules.Catalog;
using Knock.Market.Api.Modules.Media;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Assistant.Services.Vision;

/// <summary>Valores del contrato (spec 067, §5.1). <c>azure_vision</c> es aprendizaje automático preentrenado más una tabla de reglas; <c>sinonimos</c> son reglas (R-14).</summary>
internal static class ContratoDeSugerencia
{
    public const string Sugerido = "sugerido";
    public const string SinSugerencia = "sin_sugerencia";
    public const string AzureVision = "azure_vision";
    public const string Sinonimos = "sinonimos";
    public const string Ninguna = "ninguna";
    public const string Disabled = "disabled";
    public const string Unavailable = "unavailable";
    public const string Limit = "limit";
    public const string NoMatch = "no_match";
}

/// <summary>Contadores de la función (spec 067, R-12): solo estado, fuente, motivo y latencia; sin persona, archivo, etiquetas ni texto.</summary>
internal sealed class SugerenciaOficioMetrics : IDisposable
{
    public const string MeterName = "Knock.SugerenciaOficio";

    private readonly Meter _meter = new(MeterName);
    private readonly Counter<long> _responses;
    private readonly Counter<long> _calls;
    private readonly Histogram<double> _duration;

    public SugerenciaOficioMetrics()
    {
        _responses = _meter.CreateCounter<long>("knock.sugerencia_oficio.responses");
        _calls = _meter.CreateCounter<long>("knock.sugerencia_oficio.vision_calls");
        _duration = _meter.CreateHistogram<double>("knock.sugerencia_oficio.duration", "s");
    }

    public void Call(bool success) => _calls.Add(1, new KeyValuePair<string, object?>("result", success ? "ok" : "failed"));

    public void Response(SugerenciaOficioResponse response, TimeSpan elapsed)
    {
        var tags = new TagList { { "estado", response.Estado }, { "fuente", response.Fuente }, { "motivo", response.MotivoRespaldo ?? string.Empty } };
        _responses.Add(1, tags);
        _duration.Record(elapsed.TotalSeconds, tags);
    }

    public void Dispose() => _meter.Dispose();
}

/// <summary>
/// Sugerencia de oficio (spec 067): dueño de la foto, tope atómico antes de llamar, etiquetas de Azure traducidas con la tabla y respaldo por sinónimos de la spec 027. El consentimiento ya llegó
/// validado. Solo sugiere y no guarda nada. Devuelve <see langword="null"/> cuando la foto no es usable (404 uniforme).
/// </summary>
internal sealed partial class SugerenciaOficioService(
    IOptions<SugerenciaOficioOptions> options, IMediaApi media, ICatalogApi catalog, IClasificadorDeFoto classifier, IConsumoSugerencia quota, TablaEtiquetaOficio table,
    SugerenciaOficioMetrics metrics, TimeProvider clock, ILogger<SugerenciaOficioService> logger)
{
    private const string _photoUse = "solicitud";

    public async Task<SugerenciaOficioResponse?> SugerirAsync(string sub, SugerenciaOficioBody body, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(sub);
        ArgumentNullException.ThrowIfNull(body);
        var start = clock.GetTimestamp();
        var response = await ResolveAsync(sub, body, cancellationToken);
        if (response is not null)
        {
            var elapsed = clock.GetElapsedTime(start);
            metrics.Response(response, elapsed);
            LogResponse(logger, response.Estado, response.Fuente, response.MotivoRespaldo ?? string.Empty, response.Sugerencias.Count, (long)elapsed.TotalMilliseconds);
        }

        return response;
    }

    private async Task<SugerenciaOficioResponse?> ResolveAsync(string sub, SugerenciaOficioBody body, CancellationToken cancellationToken)
    {
        var text = body.Texto?.Trim();
        // Apagado: no se lee la foto ni se llama a Azure (R-10).
        if (!options.Value.Habilitado)
        {
            return await FallbackAsync(text, ContratoDeSugerencia.Disabled, cancellationToken);
        }

        // Solo texto: no hay foto que analizar y el contrato no tiene un motivo propio para ello.
        if (body.ArchivoId is null)
        {
            return await FallbackAsync(text, ContratoDeSugerencia.NoMatch, cancellationToken);
        }

        try
        {
            return await AnalyzeAsync(sub, Guid.ParseExact(body.ArchivoId, "N"), text, cancellationToken);
        }
        catch (Exception ex) when (IsDependencyFailure(ex) && !cancellationToken.IsCancellationRequested)
        {
            LogDependencyFailure(logger, ex.GetType().Name);
            return await FallbackAsync(text, ContratoDeSugerencia.Unavailable, cancellationToken);
        }
    }

    private async Task<SugerenciaOficioResponse?> AnalyzeAsync(string sub, Guid fileId, string? text, CancellationToken cancellationToken)
    {
        if (!await media.IsReadyOwnedAndUsedForAsync(fileId, sub, _photoUse, cancellationToken))
        {
            return null;
        }

        var reservation = await quota.ReservarAsync(sub, cancellationToken);
        if (reservation != ReservaDeSugerencia.Reservada)
        {
            var reason = reservation == ReservaDeSugerencia.TopeAgotado ? ContratoDeSugerencia.Limit : ContratoDeSugerencia.Unavailable;
            return await FallbackAsync(text, reason, cancellationToken);
        }

        if (await media.ReadReducedPhotoAsync(fileId, sub, _photoUse, cancellationToken) is not { } photo)
        {
            return null;
        }

        var (labels, retryDenied) = await classifier.ClasificarAsync(photo, token => quota.ReservarAsync(sub, token), cancellationToken);
        metrics.Call(labels is not null);
        if (labels is null)
        {
            var reason = retryDenied == ReservaDeSugerencia.TopeAgotado ? ContratoDeSugerencia.Limit : ContratoDeSugerencia.Unavailable;
            return await FallbackAsync(text, reason, cancellationToken);
        }

        var trades = table.Traducir(labels, await catalog.ListActiveTradesAsync(cancellationToken), options.Value.Umbral);
        return trades.Count == 0
            ? await FallbackAsync(text, ContratoDeSugerencia.NoMatch, cancellationToken)
            : new SugerenciaOficioResponse(ContratoDeSugerencia.Sugerido, ContratoDeSugerencia.AzureVision, null,
                [.. trades.Select(t => new OficioSugeridoResponse(t.OficioClave, t.Nombre, Math.Round(t.Puntaje, 4)))]);
    }

    /// <summary>Respaldo de R-07: detección por palabras y sinónimos si vino texto; si no entiende nada o no hay texto, <c>sin_sugerencia</c> con fuente <c>ninguna</c>.</summary>
    private async Task<SugerenciaOficioResponse> FallbackAsync(string? text, string reason, CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Clave, string Nombre)> found = [];
        if (!string.IsNullOrEmpty(text))
        {
            try
            {
                found = await catalog.DetectTradesByTextAsync(text, cancellationToken);
            }
            catch (Exception ex) when (IsDependencyFailure(ex) && !cancellationToken.IsCancellationRequested)
            {
                LogDependencyFailure(logger, ex.GetType().Name);
            }
        }

        return found.Count == 0
            ? new SugerenciaOficioResponse(ContratoDeSugerencia.SinSugerencia, ContratoDeSugerencia.Ninguna, reason, [])
            : new SugerenciaOficioResponse(ContratoDeSugerencia.Sugerido, ContratoDeSugerencia.Sinonimos, reason,
                [.. found.Take(TablaEtiquetaOficio.MaximoDeSugerencias).Select(t => new OficioSugeridoResponse(t.Clave, t.Nombre, null))]);
    }

    private static bool IsDependencyFailure(Exception ex) =>
        ex is RequestFailedException or AuthenticationFailedException or MongoException or IOException or TimeoutException or HttpRequestException;

    [LoggerMessage(Level = LogLevel.Information, Message = "Trade suggestion: estado={Estado} fuente={Fuente} motivo={Motivo} sugerencias={Count} latenciaMs={LatencyMs}.")]
    private static partial void LogResponse(ILogger logger, string estado, string fuente, string motivo, int count, long latencyMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trade suggestion dependency failed ({ErrorType}); using the fallback.")]
    private static partial void LogDependencyFailure(ILogger logger, string errorType);
}
