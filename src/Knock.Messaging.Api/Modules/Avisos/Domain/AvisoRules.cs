using System.Globalization;
using System.Text.RegularExpressions;

namespace Knock.Messaging.Api.Modules.Avisos.Domain;

internal enum WindowDecision
{
    Send,
    Suppress,
}

/// <summary>Reglas puras de la spec 037: carga v1 cerrada (R-04), solo datos (R-05), clave de deduplicación (R-06) y ventana de mensaje nuevo (R-07).</summary>
internal static partial class AvisoRules
{
    public static readonly TimeSpan MessageWindow = TimeSpan.FromMinutes(5);

    public const string NewMessageEvent = "mensaje_nuevo";

    private static readonly Dictionary<string, string> _typeByEvent = new(StringComparer.Ordinal)
    {
        ["solicitud_nueva"] = "cotizaciones",
        ["solicitud_sin_tecnicos"] = "cotizaciones",
        ["cotizacion_nueva"] = "cotizaciones",
        ["cotizacion_aceptada"] = "visitas",
        ["visita_afectada"] = "visitas",
        [ReportDecidedEvent] = "sistema",
        [ReviewHiddenEvent] = "sistema",
        [ReviewCreatedEvent] = "visitas",
        [TechnicianAbsentEvent] = "visitas",
        [BlockedVisitEvent] = "seguridad",
        ["solicitud_cancelada"] = "cotizaciones",
        ["solicitud_vencida"] = "cotizaciones",
        ["cotizacion_vencida"] = "cotizaciones",
        [NewMessageEvent] = "mensajes",
        [ExportReadyEvent] = "sistema",
        [RecoveryRequestedEvent] = "seguridad",
        ["reprogramacion_propuesta"] = "visitas",
        ["visita_reprogramada"] = "visitas",
        ["reprogramacion_sin_cambio"] = "visitas",
        ["visita_cancelada"] = "visitas",
        ["cliente_ausente"] = "visitas",
        ["visita_terminada"] = "visitas",
        ["cotizacion_final_nueva"] = "visitas",
        ["cotizacion_final_respondida"] = "visitas",
        ["ajuste_precio_nuevo"] = "visitas",
        ["ajuste_precio_respondido"] = "visitas",
        [AccountUnavailableEvent] = "sistema",
        [TechnicianUnavailableEvent] = "sistema",
        [VisitReminderEvent] = "visitas",
    };

    public const string SessionRevokedEvent = "sesion_revocada";

    /// <summary>Aviso de texto fijo a quien es parte de un reporte decidido (spec 053 R-20, enmienda de la 037 del 2026-11-23): nunca lleva gravedad, motivo ni datos del reporte; no distingue rol.</summary>
    public const string ReportDecidedEvent = "reporte_decidido";

    /// <summary>Aviso de texto fijo al técnico cuando una opinión suya se oculta (spec 061, R-07a): sin motivo ni datos de la opinión.</summary>
    public const string ReviewHiddenEvent = "opinion_oculta";

    /// <summary>Aviso de texto fijo al técnico cuando recibe una opinión nueva (spec 051, AVI-01 y AVI-02): sin calificación, texto, fotos ni nombre de quien la escribió.</summary>
    public const string ReviewCreatedEvent = "opinion_nueva";

    /// <summary>Aviso de texto fijo al técnico cuando el cliente reporta que no llegó a su visita (spec 064, R-07, R-08 y D-01): sin nombre ni datos del cliente ni de la visita, sin acusar y sin penalización.</summary>
    public const string TechnicianAbsentEvent = "tecnico_no_se_presento";

    /// <summary>Aviso de seguridad al cliente cuando su visita se bloquea por tres códigos de llegada incorrectos (HU-038 CA3; spec 022, enmienda 2026-12-03): no apagable.</summary>
    public const string BlockedVisitEvent = "visita_bloqueada";

    /// <summary>Texto fijo que la app muestra para <see cref="TechnicianAbsentEvent"/> (spec 064, D-01). La carga v1 no lo transporta: la app lo elige por el campo <c>evento</c> (spec 037, R-05).</summary>
    public const string TechnicianAbsentText = "El cliente reportó que no llegaste a tu visita. Si crees que es un error, contacta a soporte.";

    /// <summary>Aviso de texto fijo y sin enlace de que la exportación de los datos propios está lista (spec 039, R-22, enmienda del 2026-11-23): no distingue rol; la app pide el enlace al abrirlo.</summary>
    public const string ExportReadyEvent = "exportacion_lista";

    /// <summary>Aviso de seguridad de texto fijo a la cuenta cuando alguien pide recuperar su acceso con otro número (spec 039, SEL-03 a): categoría <c>seguridad</c>, no apagable, sin el número nuevo ni rol.</summary>
    public const string RecoveryRequestedEvent = "recuperacion_solicitada";

    /// <summary>Aviso de texto fijo a la contraparte de una persona cuya cuenta se eliminó (spec 039, ELI-04; spec 037, PRE-02): categoría <c>sistema</c>, sin nombre ni datos; el rol es el de quien lo recibe.</summary>
    public const string AccountUnavailableEvent = "cuenta_no_disponible";

    /// <summary>Aviso de texto fijo al cliente cuando el técnico ya no está disponible (spec 039, ELI-04; spec 046, PRO-D01): categoría <c>sistema</c>.</summary>
    public const string TechnicianUnavailableEvent = "tecnico_no_disponible";

    /// <summary>Recordatorio de texto fijo de una visita confirmada (spec 050, REC-01; spec 037, PRE-02): categoría <c>visitas</c>, 24 horas o 1 hora antes según <c>horas</c>.</summary>
    public const string VisitReminderEvent = "visita_recordatorio";

    /// <summary>Horas de anticipación que acepta <see cref="VisitReminderEvent"/> (spec 054, TAR-03).</summary>
    public static readonly IReadOnlyList<int> ReminderHours = [24, 1];

    /// <summary>Categorías que la persona no puede apagar (spec 044, D-06 y enmienda del 2026-11-24).</summary>
    private static readonly string[] _alwaysOnCategories = ["seguridad", "sistema"];

    /// <summary>Categoría que viene apagada si la persona nunca eligió nada (spec 044, R-13).</summary>
    private const string _offByDefaultCategory = "promociones";

    public const string ClientRole = "cliente";

    public const string TechnicianRole = "tecnico";

    /// <summary>Rol que recibe cada evento; <c>null</c> si lo reciben ambos (<c>mensaje_nuevo</c>). Un rol que no corresponde al tipo es 422 (R-11, CA-16).</summary>
    private static readonly Dictionary<string, string?> _roleByEvent = new(StringComparer.Ordinal)
    {
        ["solicitud_nueva"] = TechnicianRole,
        ["solicitud_sin_tecnicos"] = ClientRole,
        ["cotizacion_nueva"] = ClientRole,
        ["cotizacion_aceptada"] = TechnicianRole,
        ["visita_afectada"] = ClientRole,
        [ReportDecidedEvent] = null,
        [ReviewHiddenEvent] = TechnicianRole,
        [ReviewCreatedEvent] = TechnicianRole,
        [TechnicianAbsentEvent] = TechnicianRole,
        [BlockedVisitEvent] = ClientRole,
        ["solicitud_cancelada"] = TechnicianRole,
        ["solicitud_vencida"] = ClientRole,
        ["cotizacion_vencida"] = TechnicianRole,
        [NewMessageEvent] = null,
        [ExportReadyEvent] = null,
        [RecoveryRequestedEvent] = null,
        ["reprogramacion_propuesta"] = null,
        ["visita_reprogramada"] = null,
        ["reprogramacion_sin_cambio"] = null,
        ["visita_cancelada"] = null,
        ["cliente_ausente"] = ClientRole,
        ["visita_terminada"] = ClientRole,
        ["cotizacion_final_nueva"] = ClientRole,
        ["cotizacion_final_respondida"] = TechnicianRole,
        ["ajuste_precio_nuevo"] = ClientRole,
        ["ajuste_precio_respondido"] = TechnicianRole,
        [AccountUnavailableEvent] = null,
        [TechnicianUnavailableEvent] = ClientRole,
        [VisitReminderEvent] = null,
    };

    /// <summary>Si el evento es del catálogo cerrado (los de la carga v1 o <c>sesion_revocada</c>).</summary>
    public static bool IsCatalogType(string? tipo) =>
        tipo is not null && (tipo == SessionRevokedEvent || _typeByEvent.ContainsKey(tipo));

    /// <summary>Si <paramref name="rol"/> corresponde a <paramref name="tipo"/> (R-11).</summary>
    public static bool RoleMatches(string tipo, string? rol) =>
        _roleByEvent.TryGetValue(tipo, out var expected)
        && (rol is null ? tipo is ReportDecidedEvent or ExportReadyEvent or RecoveryRequestedEvent : rol is ClientRole or TechnicianRole && (expected is null || expected == rol));

    /// <summary>Los campos que la carga v1 puede llevar y ningún otro (R-04).</summary>
    public static readonly IReadOnlyList<string> PayloadFields = ["v", "tipo", "evento", "recurso", "aviso", "conversacion"];

    /// <summary>
    /// Si la persona quiere recibir el push de la <paramref name="category"/> (spec 037, PRE-01): seguridad y sistema siempre; si no, lo que guardó o el valor por omisión (promociones apagada, las demás
    /// encendidas). Misma regla que <c>NoticeRules.Effective</c> de la spec 044, que este módulo no puede referenciar (CA-037-10).
    /// </summary>
    public static bool PreferenceEnabled(string category, IReadOnlyDictionary<string, bool>? stored) =>
        _alwaysOnCategories.Contains(category, StringComparer.Ordinal)
        || (stored is not null && stored.TryGetValue(category, out var value) ? value : !string.Equals(category, _offByDefaultCategory, StringComparison.Ordinal));

    public static bool TryGetType(string evento, out string tipo) => _typeByEvent.TryGetValue(evento ?? "", out tipo!);

    public static bool IsValidResource(string? recurso) => recurso is not null && ResourcePattern().IsMatch(recurso);

    /// <summary>Arma la carga v1 como datos planos de FCM (valores de texto). Devuelve null si el evento o el recurso no son válidos; nunca agrega otros campos (R-04, R-05).</summary>
    public static IReadOnlyDictionary<string, string>? BuildPayload(string evento, string? recurso, string? conversacion, Guid aviso)
    {
        if (!TryGetType(evento, out var tipo) || !IsValidResource(recurso))
        {
            return null;
        }

        var isMessage = evento == NewMessageEvent;
        if (isMessage && !IsValidResource(conversacion))
        {
            return null;
        }

        var payload = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["v"] = "1",
            ["tipo"] = tipo,
            ["evento"] = evento,
            ["recurso"] = recurso!,
            ["aviso"] = aviso.ToString("D", CultureInfo.InvariantCulture),
        };
        if (isMessage)
        {
            payload["conversacion"] = conversacion!;
        }

        return payload;
    }

    /// <summary>Clave única de envío: el mismo evento para la misma persona se envía una vez; eventos distintos sobre el mismo recurso, ambos (R-06).</summary>
    public static string DeduplicationKey(string eventoId, string destinatario) => $"{eventoId}|{destinatario}";

    /// <summary>Separa la clave de <see cref="DeduplicationKey"/> en evento y persona (el <c>eventoId</c> es opaco y no lleva <c>|</c>: el validador de la ruta interna lo exige).</summary>
    public static (string EventId, string Person) SplitDeduplicationKey(string key)
    {
        var separator = key.LastIndexOf('|', StringComparison.Ordinal);
        return separator < 1 ? throw new ArgumentException("Invalid deduplication key.", nameof(key)) : (key[..separator], key[(separator + 1)..]);
    }

    /// <summary>Primer aviso de la ventana se envía; los siguientes dentro de los 5 minutos se agrupan (R-07).</summary>
    public static WindowDecision DecideWindow(DateTime? windowStartUtc, DateTime nowUtc) =>
        windowStartUtc is null || nowUtc - windowStartUtc.Value >= MessageWindow ? WindowDecision.Send : WindowDecision.Suppress;

    /// <summary>Al cerrar la ventana se envía un único aviso más si hubo mensajes que se agruparon (R-07).</summary>
    public static bool ShouldFlushWindow(DateTime windowStartUtc, int suppressedCount, DateTime nowUtc) =>
        suppressedCount > 0 && nowUtc - windowStartUtc >= MessageWindow;

    [GeneratedRegex("^[0-9a-f]{24}$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ResourcePattern();
}
