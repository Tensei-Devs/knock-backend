namespace Knock.Identity.Api.Modules.Account.Services;

/// <summary>
/// Salida de eventos de la cuenta hacia la bandeja de salida y las tareas programadas (specs 037 y 054). La implementación escribe en esos dos mecanismos; ninguna
/// carga ni clave de negocio lleva datos personales (spec 054, R-02).
/// </summary>
internal interface IAccountOutbox
{
    /// <summary>Deja el aviso <c>sesion_revocada { sid }</c> (spec 037, R-13) para que el despachador borre los dispositivos de esa sesión.</summary>
    Task EnqueueSessionRevokedAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>Programa la tarea <c>PrepararExportacion</c> (spec 054) de la persona: reúne sus datos, arma el ZIP y la avisa con un enlace de 24 horas.</summary>
    Task EnqueueExportAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Programa la tarea <c>VencerRecuperacion</c> (spec 054) del caso de recuperación abierto de la persona en <paramref name="createdAt"/>: a los 7 días sin decidir vence (spec 039, R-21).</summary>
    Task EnqueueRecoveryExpiryAsync(string userId, DateTime createdAt, CancellationToken cancellationToken);

    /// <summary>Deja el aviso de seguridad <c>recuperacion_solicitada</c> (spec 039, SEL-03 a; spec 037) para la cuenta del <paramref name="accountSub"/>: texto fijo, sin el número nuevo; <paramref name="recoveryId"/> es el recurso que abre la app.</summary>
    Task EnqueueRecoveryRequestedNoticeAsync(string accountSub, string recoveryId, CancellationToken cancellationToken);

    /// <summary>Programa la tarea <c>EliminarCuenta</c> (spec 054) del <paramref name="accountSub"/> para cuando venza la gracia (<paramref name="deleteAt"/>). Cancelar y volver a programar crea otra tarea.</summary>
    Task EnqueueDeletionAsync(string accountSub, DateTime deleteAt, CancellationToken cancellationToken);

    /// <summary>
    /// Deja el evento <c>CuentaEliminada { sub }</c> para el <paramref name="destination"/> (<c>market</c> o <c>messaging</c>) con el número de envío <paramref name="version"/> (spec 039, ELI-03): cada reenvío es otro evento con su
    /// propio <c>_id</c>; repetir el mismo número no duplica.
    /// </summary>
    Task EnqueueAccountDeletedAsync(string accountSub, string destination, int version, CancellationToken cancellationToken);

    /// <summary>Programa la siguiente corrida de <c>VerificarEliminaciones</c> (spec 054, TAR-01) en <paramref name="due"/>; una sola tarea pendiente por instante.</summary>
    Task EnqueueDeletionCheckAsync(DateTime due, CancellationToken cancellationToken);
}
