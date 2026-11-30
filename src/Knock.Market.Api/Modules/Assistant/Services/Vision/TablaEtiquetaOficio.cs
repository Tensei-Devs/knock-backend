using System.Text.Json;

namespace Knock.Market.Api.Modules.Assistant.Services.Vision;

/// <summary>Una fila escrita a mano: etiqueta en inglés del modelo, clave de oficio y peso de 0 a 1.</summary>
internal sealed record FilaDeTabla(string Etiqueta, string OficioClave, double Peso);

internal sealed record OficioPuntuado(string OficioClave, string Nombre, double Puntaje);

/// <summary>
/// Reglas etiqueta → oficio (spec 067, R-06), versionadas en <c>tabla-etiqueta-oficio.json</c>. No son aprendizaje automático. El puntaje es el máximo de <c>confianza × peso</c> por oficio; no es una
/// probabilidad de acierto. La versión «provisional» todavía no se ajustó con las fotos de ajuste de R-13.
/// </summary>
internal sealed record TablaEtiquetaOficio(string Version, IReadOnlyList<FilaDeTabla> Filas)
{
    public const int MaximoDeSugerencias = 3;
    private const string _resource = "Assistant.Vision.tabla-etiqueta-oficio.json";

    public static TablaEtiquetaOficio Load()
    {
        using var stream = typeof(TablaEtiquetaOficio).Assembly.GetManifestResourceStream(_resource)
            ?? throw new InvalidOperationException($"Assistant resource {_resource} not found.");
        var table = JsonSerializer.Deserialize<TablaEtiquetaOficio>(stream, JsonSerializerOptions.Web);
        return table is { Filas.Count: > 0 } && table.Errores().Count == 0 ? table : throw new InvalidOperationException("The label to trade table is invalid.");
    }

    /// <summary>Fallas de forma: filas incompletas, pesos fuera de (0, 1] y filas repetidas (CA-13).</summary>
    public IReadOnlyList<string> Errores()
    {
        var errors = new List<string>();
        var seen = new HashSet<(string, string)>();
        foreach (var row in Filas)
        {
            if (string.IsNullOrWhiteSpace(row.Etiqueta) || string.IsNullOrWhiteSpace(row.OficioClave))
            {
                errors.Add("A row has no label or trade.");
                continue;
            }

            if (row.Peso is not (> 0 and <= 1))
            {
                errors.Add($"Weight out of range: {row.Etiqueta}/{row.OficioClave}.");
            }

            if (!seen.Add((row.Etiqueta.ToUpperInvariant(), row.OficioClave)))
            {
                errors.Add($"Duplicated row: {row.Etiqueta}/{row.OficioClave}.");
            }
        }

        return errors;
    }

    /// <summary>Hasta tres oficios activos que llegan al umbral, de mayor a menor puntaje (empate: por clave).</summary>
    public IReadOnlyList<OficioPuntuado> Traducir(IReadOnlyList<EtiquetaDeFoto> etiquetas, IReadOnlyList<(string Clave, string Nombre)> activos, double umbral)
    {
        ArgumentNullException.ThrowIfNull(etiquetas);
        ArgumentNullException.ThrowIfNull(activos);
        var confidence = etiquetas.GroupBy(e => e.Etiqueta, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Max(e => e.Confianza), StringComparer.OrdinalIgnoreCase);
        return [.. activos
            .Select(trade => new OficioPuntuado(trade.Clave, trade.Nombre, Filas
                .Where(row => row.OficioClave == trade.Clave && confidence.ContainsKey(row.Etiqueta))
                .Select(row => confidence[row.Etiqueta] * row.Peso)
                .DefaultIfEmpty(0)
                .Max()))
            .Where(s => s.Puntaje >= umbral)
            .OrderByDescending(s => s.Puntaje)
            .ThenBy(s => s.OficioClave, StringComparer.Ordinal)
            .Take(MaximoDeSugerencias)];
    }
}
