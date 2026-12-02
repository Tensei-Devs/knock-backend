using Knock.Identity.Api.Modules.Sesiones.Services;

namespace Knock.Identity.Api.Modules.Account.Domain;

/// <summary>Estados de la cuenta que esta spec lee y escribe (spec 015, R-07); los mismos valores que guarda Sesiones.</summary>
internal static class AccountStates
{
    public const string Active = "activa";
    public const string DeletionScheduled = "eliminacion_programada";

    /// <summary>La eliminación ya se ejecutó pero falta que cada servicio confirme (spec 039, ELI-02): la cuenta es inutilizable y conserva solo el celular cifrado hasta confirmar el borrado externo.</summary>
    public const string Deleting = "eliminando";
    public const string Deleted = "eliminada";
}

/// <summary>Códigos de negocio de la spec 039 (§5): en inglés y en snake_case, sin datos de la persona.</summary>
internal static class AccountErrorCodes
{
    public const string PhoneAlreadyRegistered = "phone_already_registered";
    public const string ExportInProgress = "export_in_progress";
    public const string ExportNotFound = "export_not_found";
    public const string ExportUnavailable = "export_unavailable";
    public const string DeletionNotAllowed = "deletion_not_allowed";
    public const string NoDeletionScheduled = "no_deletion_scheduled";
    public const string MarketUnavailable = "market_unavailable";
    public const string FirebaseUnavailable = "firebase_unavailable";
}

/// <summary>Cuenta tal como la necesita el módulo: sin el celular, solo el hash para compararlo (spec 039, R-27: la persona es siempre la del <c>sub</c>).</summary>
/// <param name="Id"><c>_id</c> (ObjectId en hexadecimal); interno del servicio.</param>
/// <param name="Sub">Identificador público de la cuenta.</param>
/// <param name="State"><c>estado</c> de la cuenta (spec 015, R-07).</param>
/// <param name="IsTechnician">Marca de técnico (spec 015).</param>
/// <param name="PhoneHash">HMAC-SHA256 del celular vigente.</param>
/// <param name="DeleteAt">Cuándo vencen los 7 días de gracia; solo con la eliminación programada.</param>
internal sealed record AccountSnapshot(string Id, string Sub, string State, bool IsTechnician, byte[] PhoneHash, DateTime? DeleteAt)
{
    /// <summary>Sin datos: un registro imprimiría el hash del celular.</summary>
    public sealed override string ToString() => nameof(AccountSnapshot);
}

/// <summary>Consentimientos que se pueden activar o retirar (spec 039, R-23); los obligatorios no se retiran por esta ruta.</summary>
internal static class ConsentTypes
{
    public const string Promotions = "promociones";
    public const string Surveys = "encuestas";
    public const string Recommendations = "recomendaciones";
    public const string PrivacyNotice = "aviso_privacidad";
    public const string Terms = "terminos";

    public static readonly IReadOnlyList<string> Optional = [Promotions, Surveys, Recommendations];

    public static readonly IReadOnlyList<string> Mandatory = [PrivacyNotice, Terms];

    public static bool IsOptional(string? type) => type is not null && Optional.Contains(type, StringComparer.Ordinal);
}

/// <summary>Un consentimiento con su versión y fecha. Un opcional que la persona nunca activó aparece con <c>Active</c> falso y sin versión ni fecha.</summary>
internal sealed record ConsentEntry(string Type, bool Active, bool Mandatory, string? Version, DateTime? ChangedAt);

/// <summary>Un consentimiento tal como está guardado en <c>usuarios.consentimientos</c>: los dos obligatorios no traen <c>Active</c>.</summary>
internal sealed record StoredConsent(string Document, string Version, DateTime At, bool? Active);

/// <summary>Arma la lista que ve la persona (spec 039, R-23): los dos obligatorios y los tres opcionales, siempre en el mismo orden.</summary>
internal static class ConsentCatalog
{
    public static IReadOnlyList<ConsentEntry> Build(IEnumerable<StoredConsent> stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        var byDocument = stored.GroupBy(consent => consent.Document, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);
        var entries = new List<ConsentEntry>();
        foreach (var type in ConsentTypes.Mandatory)
        {
            entries.Add(byDocument.TryGetValue(type, out var consent)
                ? new ConsentEntry(type, true, true, consent.Version, consent.At)
                : new ConsentEntry(type, true, true, null, null));
        }

        foreach (var type in ConsentTypes.Optional)
        {
            entries.Add(byDocument.TryGetValue(type, out var consent)
                ? new ConsentEntry(type, consent.Active == true, false, consent.Version, consent.At)
                : new ConsentEntry(type, false, false, null, null));
        }

        return entries;
    }
}

/// <summary>Versiones de los consentimientos opcionales (<c>Consentimientos:Opcionales</c>); el aviso y los términos usan las de <see cref="ConsentVersionsOptions"/>.</summary>
internal sealed class OptionalConsentOptions
{
    public const string SectionName = "Consentimientos";

    public string Opcionales { get; set; } = "1.1";
}

/// <summary>Resultado de cambiar el celular (spec 039, R-20): el índice único de <c>celularHash</c> decide si otra cuenta ya lo tiene.</summary>
internal enum PhoneChangeOutcome
{
    Changed,
    PhoneTaken,
}

/// <summary>Lo que la cuenta guarda de su exportación (spec 039, R-22): si hay una en curso y, si ya hubo una lista, el nombre de su ZIP y cuándo quedó lista. Nunca el enlace.</summary>
internal sealed record ExportStatus(bool InProgress, string? BlobName, DateTime? ReadyAt);

/// <summary>Estados que devuelve la consulta de la última exportación (spec 039, R-22).</summary>
internal static class ExportStates
{
    public const string Preparing = "en_preparacion";
    public const string Ready = "lista";
    public const string Expired = "vencida";

    /// <summary>Aprobada por el panel pero sin efecto todavía: la cuenta tuvo actividad reciente y el número solo cambia 24 horas después de creado el caso (spec 039, SEL-03 c).</summary>
    public const string ApprovedWaiting = "aprobada_en_espera";

    /// <summary>La persona titular rechazó el caso desde su aviso: la recuperación queda invalidada y no se ejecuta (spec 039, SEL-03).</summary>
    public const string RejectedByHolder = "rechazado_por_titular";
}

/// <summary>Resultado de pedir una exportación: una sola en curso por persona (spec 039, R-22).</summary>
internal enum ExportStartOutcome
{
    Started,
    AlreadyInProgress,
}

/// <summary>Estados de un caso de recuperación (spec 039, §6).</summary>
internal static class RecoveryStates
{
    public const string Pending = "pendiente";
    public const string Approved = "aprobada";
    public const string Rejected = "rechazada";
    public const string Expired = "vencida";

    /// <summary>Aprobada por el panel pero sin efecto todavía: la cuenta tuvo actividad reciente y el número solo cambia 24 horas después de creado el caso (spec 039, SEL-03 c).</summary>
    public const string ApprovedWaiting = "aprobada_en_espera";

    /// <summary>La persona titular rechazó el caso desde su aviso: la recuperación queda invalidada y no se ejecuta (spec 039, SEL-03).</summary>
    public const string RejectedByHolder = "rechazado_por_titular";
}

/// <summary>Resultado de que la persona titular rechace un caso de recuperación (spec 039, SEL-03).</summary>
internal enum RecoveryRejectOutcome
{
    Rejected,
    NotPending,
    NotFound,
}

/// <summary>Reglas de tiempo de la recuperación de acceso (spec 039, SEL-03).</summary>
internal static class RecoveryRules
{
    /// <summary>Ventana de «actividad reciente»: los 7 días anteriores a la creación del caso.</summary>
    public static readonly TimeSpan RecentActivityWindow = TimeSpan.FromDays(7);

    /// <summary>Con actividad reciente, la aprobación no surte efecto hasta este tiempo después de creado el caso.</summary>
    public static readonly TimeSpan HoldWithRecentActivity = TimeSpan.FromHours(24);
}

/// <summary>Quién pide recuperar el acceso: el tipo de cuenta que dice tener (spec 039, R-21).</summary>
internal static class RecoveryTypes
{
    public const string Technician = "tecnico";
    public const string Client = "cliente";

    public static bool IsValid(string? type) => type is Technician or Client;
}

/// <summary>Caso de recuperación de acceso (spec 039, §6 <c>recuperaciones</c>): el celular nuevo se guarda protegido igual que en <c>usuarios</c>.</summary>
internal sealed record RecoveryCase(string UserId, ProtectedPhone NewPhone, PhoneHash NewPhoneHash, string Type, DateTime CreatedAt)
{
    /// <summary>Si la cuenta tenía una sesión no revocada ni vencida con actividad en los 7 días anteriores a crear el caso (spec 039, SEL-03 b); el panel solo ve sí o no.</summary>
    public bool RecentActivity { get; init; }

    /// <summary>UID de Firebase del número nuevo, cifrado con el cifrado de campos y ligado al <c>usuarios|firebaseUid|{usuario}</c>: al ejecutarse la recuperación pasa a la cuenta (spec 039, UID-01).</summary>
    public string? FirebaseUidCipher { get; init; }

    /// <summary>Sin datos: un registro imprimiría el celular cifrado y su hash.</summary>
    public sealed override string ToString() => nameof(RecoveryCase);
}

/// <summary>Lo que Mercado reporta como abierto de una persona (spec 039, R-24): solo conteos e identificadores propios.</summary>
internal sealed record AccountPending(
    int AppointmentTotal,
    IReadOnlyList<string> AppointmentIds,
    int QuoteTotal,
    IReadOnlyList<string> QuoteIds,
    bool VisitInProgress);
