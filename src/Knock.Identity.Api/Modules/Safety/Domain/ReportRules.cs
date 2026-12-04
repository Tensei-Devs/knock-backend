namespace Knock.Identity.Api.Modules.Safety.Domain;

/// <summary>Estados de un reporte (spec 043, §6). Son los valores que se guardan.</summary>
internal static class ReportStates
{
    public const string Open = "abierto";
    public const string Decided = "decidido";
    public const string Appealed = "en_apelacion";
}

/// <summary>Referencias que un reporte puede llevar: a una solicitud, una visita o una opinión (spec 043, R-20).</summary>
internal static class ReportReferenceKinds
{
    public const string Request = "solicitud";
    public const string Visit = "visita";
    public const string Review = "opinion";

    /// <summary>Referencia de un reporte sobre una respuesta del asistente (spec 043, enmienda 2026-12-01, REP-IA-01): lleva el texto mostrado y la función; no hay persona reportada ni identificador.</summary>
    public const string AssistantResponse = "respuesta_asistente";

    public static readonly IReadOnlyList<string> All = [Request, Visit, Review];
}

/// <summary>
/// Reglas puras de los reportes (spec 043, R-20 y R-21). La lista cerrada de motivos no la fija la spec: se elige la más corta que cubre los casos del documento (acoso, fraude, mal
/// servicio, comportamiento inapropiado, peligro y otro); <c>peligro</c> es el único que implica riesgo y por eso la respuesta trae el aviso de llamar al 911.
/// </summary>
internal static class ReportRules
{
    public const string DangerReason = "peligro";

    /// <summary>Motivo del reporte que abre Identidad a partir del «no terminado» de una visita (spec 053; spec 050, R-29): el trabajo no quedó terminado es un mal servicio.</summary>
    public const string NotFinishedReason = "mal_servicio";

    /// <summary>Campo que solo lleva el reporte abierto desde una visita (su identificador): lo distingue de los que crea una persona y, con su índice único disperso, da la idempotencia por visita.</summary>
    public const string NotFinishedVisitField = "visitaNoTerminadaId";
    /// <summary>Motivo, gravedad de partida y texto del reporte que abre una visita bloqueada (HU-038 CA3). El motivo no acusa: tres códigos mal pueden ser un error.</summary>
    public const string BlockedVisitReason = "otro";
    public const string BlockedVisitSeverity = "alta";
    public const string BlockedVisitText = "La visita se bloqueó después de tres códigos de llegada incorrectos. Reporte abierto por el sistema para revisión.";

    /// <summary>Como <see cref="NotFinishedVisitField"/>, para el reporte de una visita bloqueada.</summary>
    public const string BlockedVisitField = "visitaBloqueadaId";

    public const int MinTextLength = 8;
    public const int MaxTextLength = 500;
    public const int MaxEvidence = 5;

    /// <summary>Longitud del texto de una respuesta del asistente reportada (REP-IA-01): de 1 a 4000 caracteres.</summary>
    public const int MaxAssistantTextLength = 4000;

    /// <summary>Longitud máxima de la descripción opcional de un reporte de una respuesta del asistente (REP-IA-01).</summary>
    public const int MaxAssistantDescriptionLength = MaxTextLength;

    public const string EmergencyNotice = "Si estás en peligro ahora mismo, llama al 911. Knock no es un servicio de emergencias.";

    public static readonly IReadOnlyList<string> Reasons = ["acoso", "fraude", "mal_servicio", "comportamiento_inapropiado", DangerReason, "otro"];

    /// <summary>Motivos de un reporte de una respuesta del asistente (REP-IA-01).</summary>
    public static readonly IReadOnlyList<string> AssistantReasons = ["ofensiva", "peligrosa", "incorrecta", "otro"];

    /// <summary>Funciones de IA cuya respuesta se puede reportar (REP-IA-01).</summary>
    public static readonly IReadOnlyList<string> AssistantFunctions = ["asistente", "resumen", "borrador", "rango", "bitacora", "sugerencia_oficio"];

    /// <summary>Si el reporte es sobre una respuesta del asistente: no tiene persona reportada.</summary>
    public static bool IsAssistantReport(string? referenceKind) => string.Equals(referenceKind, ReportReferenceKinds.AssistantResponse, StringComparison.Ordinal);

    /// <summary>Texto de la respuesta reportada: de 1 a 4000 caracteres (con espacios cuenta lo escrito), sin caracteres de control salvo salto de línea y tabulación.</summary>
    public static bool IsValidAssistantText(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= MaxAssistantTextLength && !text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'));

    /// <summary>Descripción opcional de un reporte del asistente: vacía o de hasta 500 caracteres, sin caracteres de control salvo el salto de línea.</summary>
    public static bool IsValidAssistantDescription(string? text) =>
        string.IsNullOrWhiteSpace(text) || (text.Trim().Length <= MaxAssistantDescriptionLength && !text.Trim().Any(c => char.IsControl(c) && c != '\n'));

    /// <summary>El aviso de emergencia si el motivo implica peligro; si no, <see langword="null"/>.</summary>
    public static string? NoticeFor(string reason) => string.Equals(reason, DangerReason, StringComparison.Ordinal) ? EmergencyNotice : null;

    /// <summary>Texto recortado, sin caracteres de control salvo el salto de línea, de 8 a 500 caracteres.</summary>
    public static bool IsValidText(string? text) =>
        text?.Trim() is { } trimmed
        && trimmed.Length is >= MinTextLength and <= MaxTextLength
        && !trimmed.Any(c => char.IsControl(c) && c != '\n');

    /// <summary>Una apelación solo cabe sobre una decisión ya tomada y una sola vez (R-21).</summary>
    public static bool CanBeAppealed(string state, bool hasDecision, bool hasAppeal) => hasDecision && !hasAppeal && string.Equals(state, ReportStates.Decided, StringComparison.Ordinal);
}
