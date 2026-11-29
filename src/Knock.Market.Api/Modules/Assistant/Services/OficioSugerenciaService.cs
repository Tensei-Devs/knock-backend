using System.Text.Json;
using Azure;
using Knock.Market.Api.Modules.Assistant.Data;
using Knock.Market.Api.Modules.Assistant.Dtos;
using Knock.Market.Api.Modules.Catalog;
using Knock.Market.Api.Modules.Media;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Assistant.Services;

internal sealed record VisionRule(string Etiqueta, string OficioClave, double Peso);

internal sealed class VisionTradeMap
{
    private readonly VisionRule[] _rules;

    public VisionTradeMap(VisionRule[] rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Any(rule => rule is null || string.IsNullOrWhiteSpace(rule.Etiqueta) || string.IsNullOrWhiteSpace(rule.OficioClave)
            || !(rule.Peso is >= 0 and <= 1))
            || rules.Select(rule => (rule.Etiqueta.ToUpperInvariant(), rule.OficioClave)).Distinct().Count() != rules.Length)
        {
            throw new InvalidDataException("Invalid or duplicated Vision trade rule.");
        }

        _rules = rules;
    }

    public static VisionTradeMap Load()
    {
        using var file = typeof(VisionTradeMap).Assembly.GetManifestResourceStream("Assistant.VisionTradeMap.json")
            ?? throw new InvalidDataException("Vision trade rule file is missing.");
        return new(JsonSerializer.Deserialize<VisionRule[]>(file, JsonSerializerOptions.Web) ?? []);
    }

    public bool IsCalibrated => _rules.Length > 0;

    public OficioSugerido[] Rank(VisionTag[] tags, IReadOnlyList<(string Clave, string Nombre)> activeTrades, double threshold)
    {
        var names = activeTrades.ToDictionary(trade => trade.Clave, trade => trade.Nombre, StringComparer.Ordinal);
        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var rule in _rules.Where(rule => names.ContainsKey(rule.OficioClave)))
        {
            foreach (var tag in tags.Where(tag => tag is { Confidence: >= 0 and <= 1 }
                && string.Equals(tag.Name, rule.Etiqueta, StringComparison.OrdinalIgnoreCase)))
            {
                var score = tag.Confidence * rule.Peso;
                if (score >= threshold)
                {
                    scores[rule.OficioClave] = Math.Max(score, scores.GetValueOrDefault(rule.OficioClave));
                }
            }
        }

        return [.. scores.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(3)
            .Select(pair => new OficioSugerido(pair.Key, names[pair.Key], pair.Value))];
    }
}

internal sealed class VisionCircuit(TimeProvider clock)
{
    private readonly Lock _gate = new();
    private DateTimeOffset _until;
    private int _failures;

    public bool TryEnter()
    {
        lock (_gate)
        {
            return clock.GetUtcNow() >= _until;
        }
    }

    public void Record(bool success)
    {
        lock (_gate)
        {
            if (clock.GetUtcNow() < _until)
            {
                return;
            }

            _failures = success ? 0 : _failures + 1;
            if (_failures >= 5)
            {
                _until = clock.GetUtcNow().AddSeconds(60);
                _failures = 0;
            }
        }
    }
}

internal sealed class OficioSugerenciaService(
    IMediaApi media, ICatalogApi catalog, IOficioTextDetector textDetector, VisionOptions options,
    VisionTradeMap mapping, IClasificadorDeFoto classifier, IVisionQuota quota, VisionCircuit circuit, TimeProvider clock)
{
    public async Task<OficioSugerenciaResponse?> SuggestAsync(string subject, OficioSugerenciaBody body, CancellationToken cancellationToken)
    {
        if (body.ArchivoId is null)
        {
            return await FallbackAsync(body.Texto, options.Habilitado ? "no_match" : "disabled", cancellationToken);
        }

        var photoId = Guid.ParseExact(body.ArchivoId, "N");
        try
        {
            if (!await media.IsReadyOwnedAndUsedForAsync(photoId, subject, "solicitud", cancellationToken))
            {
                return null;
            }

            if (!options.Habilitado)
            {
                return await FallbackAsync(body.Texto, "disabled", cancellationToken);
            }

            if (!mapping.IsCalibrated || options.Umbral is not (>= 0 and <= 1) || options.AnalysisUri() is null || !circuit.TryEnter())
            {
                return await FallbackAsync(body.Texto, "unavailable", cancellationToken);
            }

            var photo = await media.ReadOwnReducedRequestPhotoAsync(photoId, subject, cancellationToken);
            if (photo is null)
            {
                return null;
            }

            var (tags, reason) = await AnalyzeAsync(photo, subject, cancellationToken);
            if (tags is not null)
            {
                var active = await catalog.ListActiveTradesAsync(cancellationToken);
                var ranked = mapping.Rank(tags, active, options.Umbral.Value);
                if (ranked.Length > 0)
                {
                    return new("sugerido", "azure_vision", null, ranked);
                }
            }

            return await FallbackAsync(body.Texto, reason ?? "no_match", cancellationToken);
        }
        catch (Exception ex) when (ex is RequestFailedException or MongoException or TimeoutException)
        {
            return await FallbackAsync(body.Texto, "unavailable", cancellationToken);
        }
    }

    private async Task<(VisionTag[]? Tags, string? Reason)> AnalyzeAsync(byte[] photo, string subject, CancellationToken cancellationToken)
    {
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5), clock);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, budget.Token);
        try
        {
            for (var attempt = 0; attempt < 2 && circuit.TryEnter(); attempt++)
            {
                var admission = await quota.ReserveAsync(subject, limit.Token);
                if (admission != VisionAdmission.Reserved)
                {
                    return (null, admission == VisionAdmission.Limit ? "limit" : "unavailable");
                }

                var result = await classifier.ClassifyAsync(photo, limit.Token);
                circuit.Record(result.Tags is not null);
                if (result.Tags is not null || !result.Retry)
                {
                    return (result.Tags, result.Tags is null ? "unavailable" : null);
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && budget.IsCancellationRequested)
        {
            circuit.Record(success: false);
        }

        return (null, "unavailable");
    }

    private async Task<OficioSugerenciaResponse> FallbackAsync(string? text, string reason, CancellationToken cancellationToken)
    {
        if (text is not null)
        {
            var matches = await textDetector.DetectAsync(text.Trim(), cancellationToken);
            return new(matches.Count > 0 ? "sugerido" : "sin_sugerencia", "sinonimos", reason,
                [.. matches.Take(3).Select(match => new OficioSugerido(match.Clave, match.Nombre, null))]);
        }

        return new("sin_sugerencia", "ninguna", reason, []);
    }
}
