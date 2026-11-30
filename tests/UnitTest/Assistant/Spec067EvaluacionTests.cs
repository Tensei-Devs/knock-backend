using System.Text.Json;
using AwesomeAssertions;
using Knock.Market.Api.Modules.Assistant.Services.Vision;
using Xunit;

namespace Knock.UnitTest.Assistant;

/// <summary>
/// Spec 067 (CA-13 a CA-15): la tabla, el validador del conjunto de fotos y el cálculo del reporte, sin llamar a Azure. El conjunto real (<c>docs/evaluacion/vision-067/ficha.json</c>) todavía no
/// existe: estas pruebas usan datos sintéticos y validan el real en cuanto se agregue.
/// </summary>
public sealed class Spec067EvaluacionTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Knock.slnx")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }

    [Fact]
    public void Tabla_Usa_Oficios_Del_Catalogo_Con_Pesos_Validos_Sin_Duplicados_CA_067_13()
    {
        var table = TablaEtiquetaOficio.Load();
        using var seed = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "db", "seeds", "catalog", "oficios.json")));
        var catalog = seed.RootElement.EnumerateArray().Select(o => o.GetProperty("clave").GetString()!).ToHashSet(StringComparer.Ordinal);

        table.Errores().Should().BeEmpty();
        table.Filas.Select(f => f.OficioClave).Should().OnlyContain(key => catalog.Contains(key));
        new TablaEtiquetaOficio("x", [new("tap", "plo", 1.2), new("pipe", "plo", 0.5), new("PIPE", "plo", 0.4), new("", "plo", 0.4)]).Errores().Should().HaveCount(3);
    }

    private static readonly string[] _trades = ["ele", "plo"];

    private static Ficha Sintetica(int tuning = 4, int evaluation = 8) => new(
        _trades,
        [.. _trades.SelectMany(trade => Enumerable.Range(0, tuning + evaluation).Select(i => new FotoDeEvaluacion(
            $"{trade}-{i}", trade, i < tuning ? "ajuste" : "evaluacion", $"huella-{trade}-{i}", "Equipo", "Propia", true, true, "texto corto",
            [new EtiquetaGuardada(trade == "ele" ? "electrical wiring" : "tap", 0.9)], 100 + i)))]);

    [Fact]
    public void Conjunto_Incompleto_Repetido_O_Sin_Ficha_Se_Rechaza_CA_067_14()
    {
        EvaluacionDeVision.Validar(Sintetica()).Should().BeEmpty();
        EvaluacionDeVision.Validar(Sintetica(evaluation: 7)).Should().HaveCount(2);

        var bad = Sintetica();
        var photos = bad.Fotos.ToList();
        photos[0] = photos[0] with { Sha256 = photos[5].Sha256, Licencia = "", SinDatosPersonales = false };
        EvaluacionDeVision.Validar(bad with { Fotos = photos }).Should().HaveCount(3);
    }

    [Fact]
    public void Conjunto_Publicado_Si_Existe_Es_Valido_CA_067_14_CA_067_15()
    {
        var path = Path.Combine(Root(), "docs", "evaluacion", "vision-067", "ficha.json");
        if (!File.Exists(path))
        {
            return; // Pendiente: T-01 y la corrida real autorizada.
        }

        var sheet = JsonSerializer.Deserialize<Ficha>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
        EvaluacionDeVision.Validar(sheet).Should().BeEmpty();
    }

    [Fact]
    public void Reporte_Compara_Azure_Con_Las_Lineas_Base_Y_La_Combinacion_CA_067_15()
    {
        var sheet = Sintetica();
        var photos = sheet.Fotos.Select(f => f.Id == "plo-4" ? f with { Etiquetas = null } : f).ToList();
        sheet = sheet with { Fotos = photos };
        var table = TablaEtiquetaOficio.Load();
        var trades = new[] { ("ele", "Electricidad"), ("plo", "Plomería") };
        IReadOnlyList<string> Azure(FotoDeEvaluacion photo) => photo.Etiquetas is null
            ? []
            : [.. table.Traducir([.. photo.Etiquetas.Select(e => new EtiquetaDeFoto(e.Etiqueta, e.Confianza))], trades, 0.5).Select(s => s.OficioClave)];
        string[] synonyms = ["plo"];

        var azure = EvaluacionDeVision.Medir(sheet, Azure);
        var frequent = EvaluacionDeVision.Medir(sheet, _ => [EvaluacionDeVision.MasFrecuente(sheet)]);
        var combined = EvaluacionDeVision.Medir(sheet, f => Azure(f) is { Count: > 0 } found ? found : synonyms);

        azure.ExactitudPrimero.Should().BeApproximately(15.0 / 16, 1e-9);
        azure.SinSugerencia.Should().BeApproximately(1.0 / 16, 1e-9);
        azure.Matriz[("plo", EvaluacionDeVision.Ninguno)].Should().Be(1);
        azure.F1Macro.Should().BeApproximately((1.0 + (14.0 / 15)) / 2, 1e-9);
        frequent.ExactitudPrimero.Should().Be(0.5);
        combined.ExactitudEntreTres.Should().Be(1);
        EvaluacionDeVision.Operacion(sheet).Should().Be((111, 1.0 / 16));
    }
}
