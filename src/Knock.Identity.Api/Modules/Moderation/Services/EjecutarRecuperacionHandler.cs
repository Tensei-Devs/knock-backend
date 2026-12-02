using Knock.Identity.Api.Hosting.Procesos.TareasProgramadas;
using MongoDB.Bson;

namespace Knock.Identity.Api.Modules.Moderation.Services;

/// <summary>
/// Tarea <c>EjecutarRecuperacion</c> (spec 039, SEL-03 c; spec 054, R-09). Cuando se cumplen las 24 horas de un caso aprobado con actividad reciente, cambia el número de la cuenta y cierra sus sesiones. Es idempotente: si el
/// titular rechazó el caso, venció o ya se ejecutó, no cambia nada. La clave de la tarea es el identificador del caso, solo un identificador.
/// </summary>
internal sealed partial class EjecutarRecuperacionHandler(IRecoveryExecution execution, ILogger<EjecutarRecuperacionHandler> logger) : IManejadorDeTarea
{
    public string Tipo => CatalogoDeTareas.EjecutarRecuperacion;

    public async Task HandleAsync(TareaReservada task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (!ObjectId.TryParse(task.ClaveNegocio, out var id))
        {
            LogBadKey(logger);
            return;
        }

        var executed = await execution.ExecuteWaitingAsync(id, cancellationToken);
        LogDone(logger, executed);
    }

    [LoggerMessage(EventId = 3924, Level = LogLevel.Warning, Message = "Recovery execution task ignored: the business key is not valid")]
    private static partial void LogBadKey(ILogger logger);

    [LoggerMessage(EventId = 3925, Level = LogLevel.Information, Message = "Recovery execution task ran; executed a case: {Executed}")]
    private static partial void LogDone(ILogger logger, bool executed);
}
