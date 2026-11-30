using Knock.Market.Api.Common.Accounts;
using Knock.Market.Api.Modules.Requests.Data;

namespace Knock.Market.Api.Modules.Requests.Services;

/// <summary>Repite el borrado de una cuenta eliminada: la misma operación idempotente que consume <c>CuentaEliminada</c>.</summary>
internal delegate Task EraseDeletedAccount(string sub, CancellationToken cancellationToken);

/// <summary>
/// Barrido de las cuentas eliminadas (spec 020, enmienda del 2026-11-29): reintenta el borrado que quedó pendiente hasta lograrlo y, <see cref="RetentionDays"/> días después de la
/// eliminación, disocia el historial con un seudónimo al azar y borra el registro de la cuenta. Un fallo en una persona no detiene a las demás; los registros no llevan identificadores.
/// </summary>
internal sealed partial class DeletedAccountsSweeper(
    IDeletedAccountStore store,
    EraseDeletedAccount erase,
    IEnumerable<IAccountEraser> erasers,
    TimeProvider clock,
    ILogger<DeletedAccountsSweeper> logger)
{
    /// <summary>Días que el historial de Mercado conserva el identificador de una cuenta eliminada.</summary>
    public const int RetentionDays = 365;

    public const string PseudonymPrefix = "eliminada-";
    private const int _batch = 20;

    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var sub in (await store.PendingErasureAsync(_batch, cancellationToken)).Select(account => account.Sub))
        {
            // El borrado marca la cuenta como borrada al terminar; aquí solo se anota el intento.
            await TryAsync(sub, now, async () =>
            {
                await erase(sub, cancellationToken);
                await store.MarkErasedAsync(sub, now, cancellationToken);
            }, cancellationToken);
        }

        var due = await store.DueForDissociationAsync(now.AddDays(-RetentionDays), _batch, cancellationToken);
        foreach (var sub in due.Select(account => account.Sub))
        {
            await TryAsync(sub, now, async () =>
            {
                await DissociateAsync(sub, cancellationToken);
                await store.ForgetAsync(sub, cancellationToken);
            }, cancellationToken);
        }
    }

    private async Task DissociateAsync(string sub, CancellationToken cancellationToken)
    {
        // El seudónimo se guarda antes de usarlo: un reintento usa el mismo y el historial de las otras partes no se divide.
        var pseudonym = await store.PseudonymAsync(sub, PseudonymPrefix + Guid.NewGuid().ToString("N"), cancellationToken);
        foreach (var eraser in erasers)
        {
            await eraser.DissociateAsync(sub, pseudonym, cancellationToken);
        }
    }

    private async Task TryAsync(string sub, DateTime now, Func<Task> work, CancellationToken cancellationToken)
    {
        await store.MarkAttemptAsync(sub, now, cancellationToken);
        try
        {
            await work();
        }
        catch (Exception error) when (!(error is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            LogRetryLater(logger, error.GetType().Name);
        }
    }

    [LoggerMessage(EventId = 6201, Level = LogLevel.Error, Message = "Deleted account cleanup failed and will be retried: {ErrorType}")]
    private static partial void LogRetryLater(ILogger logger, string errorType);
}
