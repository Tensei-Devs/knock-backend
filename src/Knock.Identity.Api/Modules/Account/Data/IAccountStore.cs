using Knock.Identity.Api.Modules.Account.Domain;
using Knock.Identity.Api.Modules.Sesiones.Services;

namespace Knock.Identity.Api.Modules.Account.Data;

/// <summary>Lo que la cuenta y los datos personales necesitan de <c>usuarios</c>, <c>sesiones</c> y <c>recuperaciones</c>; existe para probar los servicios con dobles sin MongoDB.</summary>
internal interface IAccountStore
{
    /// <summary>Cuenta por el <c>sub</c> del token; <c>null</c> si no existe.</summary>
    Task<AccountSnapshot?> FindBySubAsync(string sub, CancellationToken cancellationToken);

    /// <summary>Si algún usuario (cualquiera, también la persona que pregunta) ya tiene un celular con ese HMAC; usa el índice único <c>celularHash</c>.</summary>
    Task<bool> PhoneHashExistsAsync(byte[] phoneHash, CancellationToken cancellationToken);

    /// <summary>Ids de las sesiones abiertas de la cuenta salvo la actual (la desde la que se cambia el número).</summary>
    Task<IReadOnlyList<string>> FindOtherOpenSessionIdsAsync(string userId, string currentSessionId, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Guarda el celular nuevo (cifrado y HMAC) y revoca las demás sesiones abiertas en una sola transacción. Si el índice único de <c>celularHash</c>
    /// lo rechaza (otra cuenta lo tiene) no cambia nada. Devuelve los ids de las sesiones revocadas para cancelarlos en Redis.
    /// </summary>
    Task<(PhoneChangeOutcome Outcome, IReadOnlyList<string> RevokedSessionIds)> ChangePhoneAsync(
        string userId, ProtectedPhone phone, PhoneHash hash, string currentSessionId, DateTime now, CancellationToken cancellationToken);

    /// <summary>Cuenta que tiene ese HMAC de celular; <c>null</c> si ninguna.</summary>
    Task<AccountSnapshot?> FindByPhoneHashAsync(byte[] phoneHash, CancellationToken cancellationToken);

    /// <summary>
    /// Crea el caso de recuperación en estado <c>pendiente</c> salvo que la persona ya tenga uno pendiente (la regla de estado evita duplicados por un
    /// reintento): en ese caso conserva el primero y no escribe nada. Devuelve si se creó uno nuevo.
    /// </summary>
    Task<bool> CreateRecoveryCaseIfNoneOpenAsync(RecoveryCase recoveryCase, CancellationToken cancellationToken);

    /// <summary>Si la cuenta tiene al menos una sesión no revocada ni vencida con <c>ultimaActividad</c> desde <paramref name="since"/> (spec 039, SEL-03 b).</summary>
    Task<bool> HasRecentActivityAsync(string userId, DateTime since, DateTime now, CancellationToken cancellationToken);

    /// <summary>Identificador del caso <c>pendiente</c> de la persona, para el aviso <c>recuperacion_solicitada</c>; <c>null</c> si no hay.</summary>
    Task<string?> FindOpenRecoveryIdAsync(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// La persona titular rechaza su caso <c>pendiente</c> o <c>aprobada_en_espera</c>: pasa a <c>rechazado_por_titular</c> en una sola operación condicionada al estado. <see cref="RecoveryRejectOutcome.NotFound"/> si el caso
    /// no existe o no es de esa persona (no se distingue); <see cref="RecoveryRejectOutcome.NotPending"/> si ya se ejecutó, venció o se decidió (spec 039, SEL-03).
    /// </summary>
    Task<RecoveryRejectOutcome> RejectRecoveryByHolderAsync(string userId, string recoveryId, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Pasa a <c>vencida</c> el caso <c>pendiente</c> de la persona creado en el segundo Unix <paramref name="createdAtSeconds"/> (spec 039, R-21; tarea <c>VencerRecuperacion</c>). Falso si ya se decidió
    /// o no existe: la tarea es idempotente.
    /// </summary>
    Task<bool> ExpireRecoveryAsync(string userId, long createdAtSeconds, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Marca la exportación en curso con una sola operación condicionada a que no haya otra (una por persona, spec 039 R-22): si ya hay una, no escribe
    /// nada. La marca la quita la tarea <c>PrepararExportacion</c> (spec 054) al terminar.
    /// </summary>
    Task<ExportStartOutcome> TryStartExportAsync(string userId, DateTime now, CancellationToken cancellationToken);

    /// <summary>Guarda en la cuenta el ZIP de la última exportación lista (solo el nombre del blob y el instante): la consulta <c>GET /me/exportaciones/ultima</c> firma el enlace al pedirlo.</summary>
    Task SetLastExportAsync(string userId, string blobName, DateTime readyAt, CancellationToken cancellationToken);

    /// <summary>Estado de la exportación de la cuenta con ese <paramref name="sub"/>; <c>null</c> si la cuenta no existe.</summary>
    Task<ExportStatus?> FindExportStatusAsync(string sub, CancellationToken cancellationToken);

    /// <summary>Quita la marca de exportación en curso (se usa si la tarea no se pudo encolar).</summary>
    Task ClearExportAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Consentimientos guardados de la cuenta; <c>null</c> si la cuenta no existe.</summary>
    Task<IReadOnlyList<StoredConsent>?> FindConsentsAsync(string sub, CancellationToken cancellationToken);

    /// <summary>
    /// Activa o retira un consentimiento opcional guardando tipo, versión y fecha. Lee y escribe con la <c>version</c> del documento como condición y
    /// reintenta si otra escritura se adelantó, así dos cambios simultáneos no se pisan. <c>null</c> si la cuenta no existe.
    /// </summary>
    Task<StoredConsent?> SetOptionalConsentAsync(string sub, string type, bool active, string version, DateTime now, CancellationToken cancellationToken);

    /// <summary>Cuándo se abrió la sesión <paramref name="sessionId"/> de la cuenta (su <c>creadoEn</c>); <c>null</c> si no existe o no es de esa cuenta.</summary>
    Task<DateTime?> FindSessionStartAsync(string sessionId, string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Programa la eliminación con una sola operación condicionada a que la cuenta esté <c>activa</c>: pasa a <c>eliminacion_programada</c> con
    /// <c>eliminarEn</c> (el compuesto <c>estado + eliminarEn</c> es lo que lee el proceso de borrado). Falso si ya estaba programada o no está activa.
    /// </summary>
    Task<bool> ScheduleDeletionAsync(string userId, DateTime deleteAt, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Cancela la eliminación con una sola operación condicionada a que esté programada y su gracia no haya vencido: la cuenta vuelve a <c>activa</c> y
    /// se borra <c>eliminarEn</c>. Falso si no había nada que cancelar.
    /// </summary>
    Task<bool> CancelDeletionAsync(string userId, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Borra los datos personales de la cuenta y cierra sus sesiones en una sola transacción. Con <paramref name="immediate"/> falso la condición es que siga <c>eliminacion_programada</c> con la gracia vencida
    /// (<c>eliminarEn</c> menor o igual que <paramref name="now"/>); con verdadero basta con que esté <c>activa</c> o <c>eliminacion_programada</c> (spec 039, ELI-01). La cuenta queda <c>eliminando</c>, sin perfil, direcciones ni sesiones;
    /// solo conserva el celular cifrado hasta que se confirme el borrado externo (<see cref="RemovePhoneAsync"/>). <c>null</c> si no se cumple la condición (cancelada, ya borrada o gracia vigente); si se cumple, los ids de las
    /// sesiones que cerró para cancelarlos en Redis.
    /// </summary>
    Task<IReadOnlyList<string>?> EraseAccountAsync(string userId, DateTime now, bool immediate, CancellationToken cancellationToken);

    /// <summary>Los UID de Firebase de la cuenta, cifrados tal como están guardados (<c>firebaseUids</c>); vacío si no hay.</summary>
    Task<IReadOnlyList<string>> ReadFirebaseUidsAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Agrega un UID cifrado con una escritura atómica (<c>$push</c>): dos inicios de sesión a la vez no se pisan y la lista no tiene tope.</summary>
    Task PushFirebaseUidAsync(string userId, string cipher, CancellationToken cancellationToken);

    /// <summary>Quita solo los UID cifrados indicados (<c>$pull</c>); el resto no cambia.</summary>
    Task PullFirebaseUidsAsync(string userId, IReadOnlyList<string> ciphers, CancellationToken cancellationToken);

    /// <summary>El celular cifrado y la versión de su llave, o <see langword="null"/> si la cuenta ya no lo conserva.</summary>
    Task<(byte[] Ciphertext, int KeyVersion)?> ReadPhoneCiphertextAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Borra el celular cifrado de una cuenta <c>eliminando</c> (spec 039, ELI-02): el último dato personal que Identidad conserva. Idempotente.</summary>
    Task RemovePhoneAsync(string userId, DateTime now, CancellationToken cancellationToken);

    /// <summary>Pasa la cuenta de <c>eliminando</c> a <c>eliminada</c> cuando los tres servicios confirmaron (spec 039, ELI-02). Idempotente.</summary>
    Task CompleteDeletionAsync(string userId, DateTime now, CancellationToken cancellationToken);
}
