namespace Knock.UnitTest.Assistant;

/// <summary>
/// Una foto de la ficha de evaluación (spec 067, R-13 y §10): grupo <c>ajuste</c> o <c>evaluacion</c>, huella SHA-256 del archivo, autoría, fuente o licencia y la revisión de privacidad. Las
/// etiquetas son las que devolvió Azure en la corrida real guardada; <see langword="null"/> significa que la llamada falló.
/// </summary>
internal sealed record FotoDeEvaluacion(
    string Id, string Oficio, string Grupo, string Sha256, string Autoria, string Licencia, bool SinMetadatos, bool SinDatosPersonales, string TextoCorto,
    IReadOnlyList<EtiquetaGuardada>? Etiquetas = null, int LatenciaMs = 0);

internal sealed record EtiquetaGuardada(string Etiqueta, double Confianza);

internal sealed record Ficha(IReadOnlyList<string> Oficios, IReadOnlyList<FotoDeEvaluacion> Fotos);

/// <summary>Indicadores de un método sobre las fotos de evaluación. La matriz usa <c>ninguno</c> cuando no hubo sugerencia.</summary>
internal sealed record Indicadores(double ExactitudPrimero, double ExactitudEntreTres, double F1Macro, double SinSugerencia, IReadOnlyDictionary<(string Real, string Predicho), int> Matriz);

/// <summary>Valida el conjunto y calcula el reporte sin llamar a Azure (CA-14 y CA-15).</summary>
internal static class EvaluacionDeVision
{
    public const string Ninguno = "ninguno";

    public static IReadOnlyList<string> Validar(Ficha ficha)
    {
        var errors = new List<string>();
        foreach (var trade in ficha.Oficios)
        {
            var tuning = ficha.Fotos.Count(f => f.Oficio == trade && f.Grupo == "ajuste");
            var evaluation = ficha.Fotos.Count(f => f.Oficio == trade && f.Grupo == "evaluacion");
            if (tuning < 4 || evaluation < 8)
            {
                errors.Add($"{trade}: hacen falta 4 fotos de ajuste y 8 de evaluación (hay {tuning} y {evaluation}).");
            }
        }

        errors.AddRange(ficha.Fotos.GroupBy(f => f.Sha256).Where(g => g.Count() > 1).Select(g => $"Foto repetida: {g.First().Id}."));
        errors.AddRange(ficha.Fotos.Where(f => string.IsNullOrWhiteSpace(f.Autoria) || string.IsNullOrWhiteSpace(f.Licencia)).Select(f => $"{f.Id}: sin autoría o licencia."));
        errors.AddRange(ficha.Fotos.Where(f => !f.SinMetadatos || !f.SinDatosPersonales).Select(f => $"{f.Id}: falta confirmar que no tiene metadatos ni datos personales."));
        return errors;
    }

    /// <summary>Línea base 1: siempre el oficio más frecuente del grupo de ajuste (empate: por clave).</summary>
    public static string MasFrecuente(Ficha ficha) =>
        ficha.Fotos.Where(f => f.Grupo == "ajuste").GroupBy(f => f.Oficio).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;

    public static Indicadores Medir(Ficha ficha, Func<FotoDeEvaluacion, IReadOnlyList<string>> predecir)
    {
        var results = ficha.Fotos.Where(f => f.Grupo == "evaluacion").Select(f => (f.Oficio, Predicted: predecir(f))).ToArray();
        var matrix = results.GroupBy(r => (r.Oficio, r.Predicted.Count > 0 ? r.Predicted[0] : Ninguno)).ToDictionary(g => g.Key, g => g.Count());
        var f1 = ficha.Oficios.Select(trade =>
        {
            var hits = matrix.GetValueOrDefault((trade, trade));
            var predicted = matrix.Where(m => m.Key.Item2 == trade).Sum(m => m.Value);
            var real = results.Count(r => r.Oficio == trade);
            return predicted + real == 0 ? 0 : 2.0 * hits / (predicted + real);
        }).Average();
        double total = results.Length;
        return new Indicadores(
            results.Count(r => r.Predicted.Count > 0 && r.Predicted[0] == r.Oficio) / total,
            results.Count(r => r.Predicted.Take(3).Contains(r.Oficio)) / total,
            f1,
            results.Count(r => r.Predicted.Count == 0) / total,
            matrix);
    }

    /// <summary>Percentil 95 (rango más cercano) de la latencia y proporción de fallos de Azure en las fotos de evaluación.</summary>
    public static (int P95Ms, double Fallos) Operacion(Ficha ficha)
    {
        var photos = ficha.Fotos.Where(f => f.Grupo == "evaluacion").ToArray();
        var latencies = photos.Select(f => f.LatenciaMs).Order().ToArray();
        return (latencies[(int)Math.Ceiling(0.95 * latencies.Length) - 1], photos.Count(f => f.Etiquetas is null) / (double)photos.Length);
    }
}
