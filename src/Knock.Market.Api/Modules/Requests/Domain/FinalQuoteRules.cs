namespace Knock.Market.Api.Modules.Requests.Domain;

/// <summary><c>code</c> de negocio de la cotización final y los ajustes de precio (spec 049, §5): en inglés y en <c>snake_case</c>, sin datos de la persona.</summary>
internal static class FinalQuoteErrorCodes
{
    public const string FinalQuoteNotAllowedCode = "final_quote_not_allowed";
    public const string FinalQuoteAlreadyDecidedCode = "final_quote_already_decided";
    public const string AdjustmentNotAllowedCode = "adjustment_not_allowed";
    public const string AdjustmentAlreadyDecidedCode = "adjustment_already_decided";
}

/// <summary>
/// Límites de monto de la cotización final y del ajuste de precio (spec 049, R-08, R-13 y R-15), sección <c>Requests:FinalQuote</c>. Los valores por omisión son los
/// históricos del código; el aumento mínimo se configura igual que los extremos.
/// </summary>
internal sealed record FinalQuoteOptions
{
    /// <summary>Sección de configuración que enlaza con este tipo.</summary>
    public const string SectionName = "Requests:FinalQuote";

    /// <summary>Precio mínimo de la cotización final y del monto de un ajuste, en pesos MXN enteros.</summary>
    public int MinPrice { get; init; } = 1;

    /// <summary>Precio máximo de la cotización final y del monto de un ajuste, en pesos MXN enteros.</summary>
    public int MaxPrice { get; init; } = 2_000_000;

    /// <summary>Aumento mínimo sobre el tope que se puede proponer en un ajuste, en pesos.</summary>
    public int MinRaise { get; init; } = 100;

    /// <summary>Los montos son positivos, el aumento mínimo también y el mínimo no supera el máximo; se valida al arrancar.</summary>
    public bool IsValid() => MinPrice > 0 && MaxPrice > 0 && MinRaise > 0 && MinPrice <= MaxPrice;
}

/// <summary>Reglas puras de la cotización final y del ajuste de precio (spec 049, R-13 a R-16): plazos, rangos de texto y monto mínimo del ajuste.</summary>
internal static class FinalQuoteRules
{
    public const string Approve = "aprueba";
    public const string Reject = "rechaza";

    // Estados de la cotización final embebida en la visita.
    public const string Sent = "enviada";
    public const string Approved = "aprobada";
    public const string Rejected = "rechazada";
    public const string Expired = "vencida";

    // Estados del ajuste de precio.
    public const string Pending = "pendiente";
    public const string AdjustmentApproved = "aprobado";
    public const string AdjustmentRejected = "rechazado";
    public const string AdjustmentExpired = "vencido";

    public const string OnlyVisitResult = "solo_visita";
    public const string FinalQuoteExpiryTask = "VencerCotizacionFinal";
    public const string AdjustmentExpiryTask = "VencerAjuste";

    public const int MinDescription = 8;
    public const int MaxDescription = 500;

    /// <summary>Largo mínimo del motivo: 10 caracteres (R-08 y §6) aunque R-15 dice 8; se toma el más estricto (PARA VALIDACIÓN DE JOSÉ).</summary>
    public const int MinReason = 10;
    public const int MaxReason = 300;

    public static readonly TimeSpan FinalQuoteValidity = TimeSpan.FromHours(48);
    public static readonly TimeSpan AdjustmentValidity = TimeSpan.FromHours(24);

    public static bool IsDecision(string? value) => value is Approve or Reject;

    /// <summary>Monto mínimo que se puede proponer sobre un tope: el tope más el aumento mínimo configurado (R-08). Nunca desborda.</summary>
    public static long MinimumAdjustedAmount(int cap, FinalQuoteOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return (long)cap + options.MinRaise;
    }

    /// <summary>
    /// Motivo del 422 cuando el ajuste no sube lo mínimo (spec 049, R-08): muestra el aumento mínimo configurado y nunca el valor enviado ni el tope de la cotización.
    /// </summary>
    public static string AdjustmentTooLowReason(FinalQuoteOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return $"The new amount must exceed the quote cap by at least {options.MinRaise} pesos.";
    }

    public static DateTime FinalQuoteExpiresAt(DateTime nowUtc) => nowUtc + FinalQuoteValidity;

    public static DateTime AdjustmentExpiresAt(DateTime nowUtc) => nowUtc + AdjustmentValidity;

    /// <summary>
    /// Estado que se informa al leer la cotización final (spec 063, R-02): una <c>enviada</c> cuyo vencimiento ya pasó se informa <c>vencida</c> aunque el ejecutor aún no la haya
    /// marcado. Se calcula, no se escribe. El instante exacto del vencimiento ya cuenta como vencido, igual que el filtro de la decisión.
    /// </summary>
    public static string EffectiveState(string storedState, DateTime expiresAtUtc, DateTime nowUtc) =>
        storedState == Sent && expiresAtUtc <= nowUtc ? Expired : storedState;

    /// <summary>Si un ajuste <c>pendiente</c> sigue vigente al leer (spec 063, R-05): uno con el vencimiento pasado se trata como vencido y no se lista.</summary>
    public static bool IsAdjustmentLive(string storedState, DateTime expiresAtUtc, DateTime nowUtc) =>
        storedState == Pending && expiresAtUtc > nowUtc;
}
