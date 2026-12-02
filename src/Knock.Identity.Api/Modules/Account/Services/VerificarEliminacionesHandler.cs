using Knock.Identity.Api.Hosting.Procesos.Reintentos;
using Knock.Identity.Api.Hosting.Procesos.TareasProgramadas;
using Knock.Identity.Api.Modules.Account.Data;
using Knock.Identity.Api.Modules.Account.Domain;

namespace Knock.Identity.Api.Modules.Account.Services;

/// <summary>
/// Tarea <c>VerificarEliminaciones</c> (spec 054, TAR-01; spec 039, ELI-02 y ELI-03), cada 15 minutos. Recorre las eliminaciones <c>eliminando</c>: para cada servicio pendiente consulta su verificación y, si todavía hay datos,
/// reenvía <c>CuentaEliminada</c> con la espera de la bandeja (de 5 s hasta 1 hora) y sin límite de intentos; Identidad confirma el suyo al borrar el usuario externo y el celular cifrado. Cuando los tres confirman, la cuenta pasa a
/// <c>eliminada</c>. A las 24 horas con algún servicio pendiente deja un registro <c>Error</c> con el servicio y los intentos (sin datos personales). Un fallo de un servicio no detiene a los demás ni a las otras cuentas.
/// </summary>
internal sealed partial class VerificarEliminacionesHandler(
    IEliminacionesStore eliminations,
    IAccountStore accounts,
    IMarketAccountClient market,
    IMessagingDeletion messaging,
    IFirebaseAccountEraser firebase,
    IAccountOutbox outbox,
    TimeProvider clock,
    ILogger<VerificarEliminacionesHandler> logger) : IManejadorDeTarea
{
    public const int Batch = 20;

    /// <summary>A partir de cuánto con un servicio pendiente se deja el registro <c>Error</c> de la alerta (spec 039, ELI-03).</summary>
    public static readonly TimeSpan ErrorAfter = TimeSpan.FromHours(24);

    private static readonly TimeSpan _longestWait = TimeSpan.FromHours(1);

    public string Tipo => AccountOutbox.DeletionCheckTask;

    /// <summary>La espera antes de reenviar tras <paramref name="attempts"/> envíos: la de la bandeja (5 s, 30 s, 2 min, 10 min) y después 1 hora, sin límite de intentos.</summary>
    public static TimeSpan Wait(int attempts) => PoliticaDeReintentos.Espera(attempts) ?? _longestWait;

    public async Task HandleAsync(TareaReservada task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        var now = clock.GetUtcNow().UtcDateTime;
        var remaining = false;
        foreach (var elimination in await eliminations.ListInProgressAsync(Batch, cancellationToken))
        {
            try
            {
                remaining |= !await CheckAsync(elimination, now, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                remaining = true;
                LogCheckFailed(logger, exception.GetType().Name);
            }
        }

        if (remaining)
        {
            await outbox.EnqueueDeletionCheckAsync(now + AccountErasureService.CheckInterval, cancellationToken);
        }
    }

    /// <returns><see langword="true"/> si la eliminación quedó completa o ya no corresponde.</returns>
    private async Task<bool> CheckAsync(EliminacionDeCuenta elimination, DateTime now, CancellationToken cancellationToken)
    {
        var account = await accounts.FindBySubAsync(elimination.Sub, cancellationToken);
        if (account is not { State: AccountStates.Deleting })
        {
            // Si la cuenta no llegó a eliminarse el registro sobra; si ya está eliminada, solo falta cerrarlo.
            await (account is { State: AccountStates.Deleted } ? eliminations.CompleteAsync(elimination.Sub, now, cancellationToken) : eliminations.DiscardAsync(elimination.Sub, cancellationToken));
            return true;
        }

        var state = elimination.Services;
        if (!state[ServiciosDeEliminacion.Identity].Confirmed && await IdentityDoneAsync(account, now, cancellationToken))
        {
            await eliminations.ConfirmAsync(elimination.Sub, ServiciosDeEliminacion.Identity, now, cancellationToken);
            state = Confirmed(state, ServiciosDeEliminacion.Identity);
        }

        foreach (var service in new[] { ServiciosDeEliminacion.Market, ServiciosDeEliminacion.Messaging }.Where(service => !state[service].Confirmed))
        {
            if (await CheckServiceAsync(elimination.Sub, service, state[service], now, cancellationToken))
            {
                state = Confirmed(state, service);
            }
        }

        if (ServiciosDeEliminacion.All.All(service => state[service].Confirmed))
        {
            await accounts.CompleteDeletionAsync(account.Id, now, cancellationToken);
            await eliminations.CompleteAsync(elimination.Sub, now, cancellationToken);
            LogCompleted(logger);
            return true;
        }

        await LogOverdueAsync(elimination, state, now, cancellationToken);
        return false;
    }

    /// <returns><see langword="true"/> si el servicio quedó confirmado; si no, reenvía el evento cuando toca por la espera.</returns>
    private async Task<bool> CheckServiceAsync(string sub, string service, ServicioDeEliminacion state, DateTime now, CancellationToken cancellationToken)
    {
        if (!await IsPendingAsync(service, sub, cancellationToken))
        {
            await eliminations.ConfirmAsync(sub, service, now, cancellationToken);
            return true;
        }

        if (state.LastAttemptAt is not { } last || now - last >= Wait(state.Attempts))
        {
            await outbox.EnqueueAccountDeletedAsync(sub, service == ServiciosDeEliminacion.Market ? "market" : "messaging", state.Attempts + 1, cancellationToken);
            await eliminations.RecordAttemptAsync(sub, service, now, cancellationToken);
        }

        return false;
    }

    /// <summary>A las 24 horas con algún servicio pendiente deja un registro <c>Error</c> por servicio, una sola vez (spec 039, ELI-03).</summary>
    private async Task LogOverdueAsync(EliminacionDeCuenta elimination, IReadOnlyDictionary<string, ServicioDeEliminacion> state, DateTime now, CancellationToken cancellationToken)
    {
        if (elimination.ErrorLogged || now - elimination.StartedAt < ErrorAfter)
        {
            return;
        }

        foreach (var service in ServiciosDeEliminacion.All.Where(service => !state[service].Confirmed))
        {
            LogStillPending(logger, service, state[service].Attempts);
        }

        await eliminations.MarkErrorLoggedAsync(elimination.Sub, cancellationToken);
    }

    /// <summary>El paso de Identidad: el borrado en el servicio externo (si lo hay) y, solo después, el celular cifrado. <see langword="false"/> si el servicio externo todavía no lo confirma.</summary>
    private async Task<bool> IdentityDoneAsync(AccountSnapshot account, DateTime now, CancellationToken cancellationToken)
    {
        if (!await firebase.EraseAsync(account.Sub, cancellationToken))
        {
            return false;
        }

        await accounts.RemovePhoneAsync(account.Id, now, cancellationToken);
        return true;
    }

    /// <summary>Si el servicio todavía guarda datos; un fallo de la consulta cuenta como pendiente (nunca se supone que terminó).</summary>
    private async Task<bool> IsPendingAsync(string service, string sub, CancellationToken cancellationToken)
    {
        try
        {
            return service == ServiciosDeEliminacion.Market
                ? await market.IsDeletionPendingAsync(sub, cancellationToken)
                : await messaging.IsDeletionPendingAsync(sub, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogVerificationUnavailable(logger, service);
            return true;
        }
    }

    private static Dictionary<string, ServicioDeEliminacion> Confirmed(IReadOnlyDictionary<string, ServicioDeEliminacion> state, string service)
    {
        var copy = new Dictionary<string, ServicioDeEliminacion>(state, StringComparer.Ordinal) { [service] = state[service] with { Confirmed = true } };
        return copy;
    }

    [LoggerMessage(EventId = 3920, Level = LogLevel.Information, Message = "Account deletion completed: every service confirmed")]
    private static partial void LogCompleted(ILogger logger);

    [LoggerMessage(EventId = 3921, Level = LogLevel.Warning, Message = "Deletion verification of {Service} is not available; it stays pending")]
    private static partial void LogVerificationUnavailable(ILogger logger, string service);

    [LoggerMessage(EventId = 3922, Level = LogLevel.Error, Message = "Account deletion still pending after 24 hours: service {Service}, {Attempts} attempts")]
    private static partial void LogStillPending(ILogger logger, string service, int attempts);

    [LoggerMessage(EventId = 3923, Level = LogLevel.Warning, Message = "Account deletion check failed and will be retried: {ErrorType}")]
    private static partial void LogCheckFailed(ILogger logger, string errorType);
}
