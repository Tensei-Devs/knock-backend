namespace Knock.Messaging.Api.Modules.Conversaciones;

/// <summary>Contrato del módulo Conversaciones para los demás módulos de Mensajería.</summary>
/// <summary>Una conversación cerrada por la eliminación de una persona: su identificador y la otra parte, con el rol que esa otra parte tiene en ella.</summary>
internal sealed record ConversacionCerradaPorEliminacion(string ConversacionId, string ContraparteId, string ContraparteRol, bool PersonaEraTecnico);

internal interface IConversacionesApi
{
    /// <summary>Deja de solo lectura las conversaciones abiertas entre las dos personas por un bloqueo (spec 043, R-18), sin borrar mensajes y con un motivo que no lo delata (R-17).</summary>
    Task<long> CloseForBlockAsync(string personA, string personB, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Deja de solo lectura las conversaciones de <paramref name="person"/> como técnica (o como cliente y como técnica si <paramref name="onlyAsTechnician"/> es falso), sin borrar mensajes y quitando el nombre de la persona eliminada
    /// (spec 030, ELI-C01). Devuelve las conversaciones así marcadas con la otra parte, para avisarle. Idempotente.
    /// </summary>
    Task<IReadOnlyList<ConversacionCerradaPorEliminacion>> CloseForDeletionAsync(string person, bool onlyAsTechnician, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Si queda alguna conversación de la persona sin marcar como cerrada por eliminación.</summary>
    Task<bool> HasOpenForPersonAsync(string person, CancellationToken cancellationToken);
}
