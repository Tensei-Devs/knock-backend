using Knock.Identity.Api.Common.Errors;
using Knock.Identity.Api.Modules.Moderation.Data;
using Knock.Identity.Api.Modules.Moderation.Domain;
using Knock.Identity.Api.Modules.Moderation.Dtos;
using Knock.Identity.Api.Modules.Panel;
using Knock.Identity.Api.Modules.Safety;
using MongoDB.Bson;

namespace Knock.Identity.Api.Modules.Moderation.Services;

// Contratos con las dependencias de la spec 053 que otras specs implementan (025 T-04, 039, 057, 059, 054). Cada uno trae un valor por omisión que FALLA CERRADO o no hace nada
// inofensivo, para que el módulo compile, se pruebe y se despliegue sin ellas; la spec dueña reemplaza el registro (TryAdd) sin tocar este módulo.

/// <summary>
/// Lee y descifra una foto de una verificación (spec 025, T-04: <c>FotoVerificacionStore</c> y la llave en Key Vault). SEGURIDAD: la foto vive solo en memoria mientras dura la respuesta; no se
/// escribe en disco, en caché ni en registros (R-21). <see langword="null"/> si no hay archivo o la llave ya se destruyó.
/// </summary>
internal interface IVerificationPhotoReader
{
    Task<VerificationPhotoContent?> ReadAsync(string verificationId, string photoType, CancellationToken cancellationToken);
}

/// <summary>Sin el almacenamiento privado de la spec 025 no hay fotos que mostrar: responde 503 y no inventa ninguna.</summary>
internal sealed class UnavailableVerificationPhotoReader : IVerificationPhotoReader
{
    public Task<VerificationPhotoContent?> ReadAsync(string verificationId, string photoType, CancellationToken cancellationToken) =>
        throw new DomainException(DomainErrorKind.ServiceUnavailable, "The private photo storage is not available.", ModerationErrorCodes.PhotosUnavailableCode);
}

/// <summary>
/// Borra los blobs de una verificación ya decidida (spec 057, <c>PurgaDeVerificacion</c>). Se invoca después de confirmar la decisión: la llave ya se destruyó en esa transacción, así que las
/// fotos son ilegibles aunque un blob sobreviva; un fallo aquí no revierte la decisión y la tarea de la spec 054 lo reintenta.
/// </summary>
internal interface IVerificationBlobPurger
{
    Task PurgeBlobsAsync(string verificationId, CancellationToken cancellationToken);
}

/// <summary>Mientras no exista el almacén de fotos (spec 025, T-04) no hay blobs que borrar.</summary>
internal sealed class NoVerificationBlobs : IVerificationBlobPurger
{
    public Task PurgeBlobsAsync(string verificationId, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>
/// Enlaces de lectura de la evidencia de un reporte (spec 053, PAN-02; spec 043, R-20): para cada imagen, su enlace y cuándo vence (de 5 minutos si la imagen es privada, spec 032, R-16). Quien emite el
/// enlace lo registra como acceso.
/// </summary>
internal interface IReportEvidenceLinks
{
    Task<IReadOnlyList<ReportEvidenceLink>> CreateAsync(IReadOnlyList<string> evidenceIds, string requesterSub, CancellationToken cancellationToken);
}

/// <summary>
/// Sin una vía hacia las imágenes de la evidencia no hay enlaces que entregar: el detalle trae la lista vacía y no inventa ninguno. Las imágenes de un reporte se guardan hoy como identificadores de 24
/// hexadecimales que Mercado, dueño del almacenamiento de imágenes (spec 032), no conoce; mientras una spec no fije cómo se suben y se leen, ninguna implementación real reemplaza a esta.
/// </summary>
internal sealed class NoReportEvidenceLinks : IReportEvidenceLinks
{
    public Task<IReadOnlyList<ReportEvidenceLink>> CreateAsync(IReadOnlyList<string> evidenceIds, string requesterSub, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReportEvidenceLink>>([]);
}

/// <summary>Resultado de decidir una recuperación de acceso (spec 039).</summary>
internal enum RecoveryDecisionOutcome
{
    NotFound,
    AlreadyDecided,
    Decided,
    PhoneTaken,
    SelfReview,
}

/// <summary>
/// Casos de recuperación de acceso que comparten la cola de verificaciones (spec 053, D-07; spec 039). Aprobar uno cambia el número de la cuenta y cierra sus sesiones en la misma transacción
/// que la auditoría (R-22); eso lo implementa la spec 039.
/// </summary>
internal interface IAccessRecoveryReviews
{
    Task<IReadOnlyList<QueuedVerification>> ListAsync(string state, DateTime from, DateTime to, ReviewCursor? after, int take, CancellationToken cancellationToken);

    Task<RecoveryDecisionOutcome> DecideAsync(ObjectId id, bool approved, string deciderSub, Func<StoreTransaction, Task> writeAudit, CancellationToken cancellationToken);
}

/// <summary>El caso de recuperación tal como lo abre el panel (spec 053, VER-04; spec 039, SEL-01 y SEL-03): sin fotos, sin biometría y sin el número nuevo.</summary>
internal sealed record RecoveryDetailRecord(
    ObjectId Id,
    string OwnerSub,
    string AccountType,
    string State,
    DateTime CreatedAt,
    bool RecentActivity,
    string? VerificationState,
    DateTime? VerifiedAt,
    DateTime? ExecuteAfter);

/// <summary>Lectura de un caso de recuperación para abrirlo en el panel (spec 039, SEL-01 y SEL-03).</summary>
internal interface IAccessRecoveryDetails
{
    /// <summary><see langword="null"/> si no existe un caso con ese identificador.</summary>
    Task<RecoveryDetailRecord?> FindDetailAsync(ObjectId id, CancellationToken cancellationToken);
}

/// <summary>Ejecuta las recuperaciones aprobadas que esperan sus 24 horas (spec 039, SEL-03 c; tarea <c>EjecutarRecuperacion</c> de la spec 054).</summary>
internal interface IRecoveryExecution
{
    /// <summary><see langword="true"/> si cambió el número y cerró las sesiones; <see langword="false"/> si el caso ya no espera (lo rechazó el titular, venció o ya se ejecutó) o su plazo no se cumple.</summary>
    Task<bool> ExecuteWaitingAsync(ObjectId id, CancellationToken cancellationToken);
}

/// <summary>Sin la spec 039 la cola de recuperaciones está vacía y ningún identificador es una recuperación.</summary>
internal sealed class NoAccessRecoveryReviews : IAccessRecoveryReviews
{
    public Task<IReadOnlyList<QueuedVerification>> ListAsync(string state, DateTime from, DateTime to, ReviewCursor? after, int take, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<QueuedVerification>>([]);

    public Task<RecoveryDecisionOutcome> DecideAsync(ObjectId id, bool approved, string deciderSub, Func<StoreTransaction, Task> writeAudit, CancellationToken cancellationToken) =>
        Task.FromResult(RecoveryDecisionOutcome.NotFound);
}

/// <summary>
/// Lo que sigue de aprobar una recuperación de acceso, ya confirmada la transacción: el aviso <c>sesion_revocada</c> a los dispositivos de cada sesión cerrada y su cancelación en Redis (specs 037 y 016). Lo implementa
/// el módulo de la cuenta (spec 039); sin él no hay nada que avisar.
/// </summary>
internal interface IRecoverySessionClosures
{
    Task AfterCommitAsync(IReadOnlyList<string> sessionIds, CancellationToken cancellationToken);

    /// <summary>Repite solo la cancelación en Redis (idempotente) cuando la primera vez falló después de confirmar; sin avisos nuevos.</summary>
    Task RetryCancellationAsync(IReadOnlyList<string> sessionIds, CancellationToken cancellationToken);
}

/// <summary>Sin el módulo de la cuenta no hay sesiones que avisar ni cancelar fuera de la base.</summary>
internal sealed class NoRecoverySessionClosures : IRecoverySessionClosures
{
    public Task AfterCommitAsync(IReadOnlyList<string> sessionIds, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task RetryCancellationAsync(IReadOnlyList<string> sessionIds, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Lo que se decidió sobre un reporte, con los identificadores (<c>ReportedId</c> es nulo en un reporte de una respuesta del asistente: sin persona reportada, spec 053 PAN-04) que necesitan los efectos y nada más (sin textos ni datos de las personas).</summary>
internal sealed record ReportDecisionApplied(string ReportId, string Severity, string Response, string ReporterId, string? ReportedId, string DeciderSub);

/// <summary>
/// La respuesta de la gravedad (spec 053, R-20): suspensión preventiva (spec 059), ocultar al técnico, advertencia o mediación, y los avisos a las dos partes sin datos de la otra (specs 054 y 037).
/// <see cref="ApplyAsync"/> corre DENTRO de la transacción de la decisión: si falla no queda nada. Devuelve los <c>sid</c> que hay que cancelar en Redis y
/// <see cref="AfterCommitAsync"/> lo hace después de confirmar (spec 059, R-08).
/// </summary>
internal interface IReportDecisionEffects
{
    Task<ReportActionResult> ApplyAsync(StoreTransaction transaction, ReportDecisionApplied decision, CancellationToken cancellationToken);

    Task AfterCommitAsync(IReadOnlyList<string> sessionIds, CancellationToken cancellationToken);
}

/// <summary>Sin efectos: la decisión se guarda y se audita sin más. Lo usan las pruebas que no ejercen la respuesta de la gravedad.</summary>
internal sealed class NoReportDecisionEffects : IReportDecisionEffects
{
    public Task<ReportActionResult> ApplyAsync(StoreTransaction transaction, ReportDecisionApplied decision, CancellationToken cancellationToken) => Task.FromResult(new ReportActionResult([], false));

    public Task AfterCommitAsync(IReadOnlyList<string> sessionIds, CancellationToken cancellationToken) => Task.CompletedTask;
}
