using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Modules.Assistant.Services.Vision;

/// <summary>Sección <c>SugerenciaOficio</c> (spec 067). Apagada por omisión (R-10). La credencial es la identidad administrada: no existe ninguna llave en la configuración.</summary>
internal sealed class SugerenciaOficioOptions
{
    public const string SectionName = "SugerenciaOficio";

    /// <summary>Máximos del nivel gratuito F0 (consulta del 2026-11-28): un tope configurado nunca los supera.</summary>
    public const int FreeTierPerMonth = 5000;
    public const int FreeTierPerMinute = 20;

    public bool Habilitado { get; set; }

    public VisionSection Vision { get; set; } = new();

    /// <summary>Puntaje mínimo (<c>confianza × peso</c>) para sugerir un oficio. Provisional hasta ajustarlo con las fotos de ajuste (R-13).</summary>
    public double Umbral { get; set; } = 0.5;

    /// <summary>Tiempo total de la llamada a Azure, reintento incluido (R-05).</summary>
    public int TiempoMaximoSegundos { get; set; } = 5;

    public LimitesDeSugerencia Limites { get; set; } = new();
}

internal sealed class VisionSection
{
    public string? Endpoint { get; set; }

    /// <summary>Versión de la API de análisis de imágenes 4.0, fija por configuración (R-05).</summary>
    public string VersionApi { get; set; } = "2023-10-01";
}

internal sealed class LimitesDeSugerencia
{
    public int LlamadasPorMes { get; set; } = 4000;

    public int LlamadasPorMinuto { get; set; } = 15;

    public int LlamadasPorPersonaPorDia { get; set; } = 5;
}

/// <summary>Valida al arrancar; los mensajes nombran la clave, nunca el valor.</summary>
internal sealed class SugerenciaOficioOptionsValidator : IValidateOptions<SugerenciaOficioOptions>
{
    public ValidateOptionsResult Validate(string? name, SugerenciaOficioOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        if (options.Habilitado && (!Uri.TryCreate(options.Vision.Endpoint, UriKind.Absolute, out var endpoint) || endpoint.Scheme != Uri.UriSchemeHttps))
        {
            failures.Add("SugerenciaOficio:Vision:Endpoint must be an absolute https URL when Habilitado is true.");
        }

        if (string.IsNullOrWhiteSpace(options.Vision.VersionApi))
        {
            failures.Add("SugerenciaOficio:Vision:VersionApi is required.");
        }

        if (options.Umbral is not (> 0 and <= 1))
        {
            failures.Add("SugerenciaOficio:Umbral must be greater than 0 and at most 1.");
        }

        if (options.TiempoMaximoSegundos is not (>= 1 and <= 30))
        {
            failures.Add("SugerenciaOficio:TiempoMaximoSegundos must be from 1 to 30.");
        }

        var limits = options.Limites;
        if (limits.LlamadasPorMes is < 1 or > SugerenciaOficioOptions.FreeTierPerMonth
            || limits.LlamadasPorMinuto is < 1 or > SugerenciaOficioOptions.FreeTierPerMinute
            || limits.LlamadasPorPersonaPorDia < 1)
        {
            failures.Add("SugerenciaOficio:Limites values must be positive and within the free tier (5000 per month, 20 per minute).");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
