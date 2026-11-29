using System.Diagnostics.Metrics;
using System.Globalization;

namespace Knock.Gateway.Hosting.AppCheck;

/// <summary>
/// Única salida de la observación (spec 065, R-08 y §7.1): el contador <c>knock.appcheck.requests</c> y, como máximo una vez por minuto, resultado y
/// ruta, el registro <c>appcheck_observacion</c>. La ruta es la plantilla; nada del token, de la persona ni del cliente sale de aquí.
/// </summary>
internal sealed partial class AppCheckRecorder : BackgroundService
{
    public const string MeterName = "Knock.Gateway.AppCheck";

    private static readonly TimeSpan _flushEvery = TimeSpan.FromSeconds(5);

    private readonly Meter _meter;
    private readonly Counter<long> _requests;
    private readonly TimeProvider _clock;
    private readonly ILogger<AppCheckRecorder> _logger;
    private readonly Lock _gate = new();
    private readonly Dictionary<(DateTimeOffset Minute, string Result, string Route), long> _counts = [];

    public AppCheckRecorder(IMeterFactory meters, TimeProvider clock, ILogger<AppCheckRecorder> logger)
    {
        ArgumentNullException.ThrowIfNull(meters);
        _meter = meters.Create(MeterName);
        _requests = _meter.CreateCounter<long>("knock.appcheck.requests");
        _clock = clock;
        _logger = logger;
    }

    public void Record(string result, string route)
    {
        _requests.Add(1, new KeyValuePair<string, object?>("resultado", result), new KeyValuePair<string, object?>("ruta", route));
        // Si el reloj falla, la excepción la atrapa el middleware: la métrica ya quedó contada.
        var minute = CurrentMinute();
        lock (_gate)
        {
            var key = (minute, result, route);
            _counts[key] = _counts.GetValueOrDefault(key) + 1;
        }
    }

    public override void Dispose()
    {
        // El medidor de la fábrica ignora esta llamada; la fábrica lo libera al apagar el host.
        _meter.Dispose();
        base.Dispose();
    }

    /// <summary>Escribe los registros de los minutos ya cerrados.</summary>
    public void Flush() => Flush(CurrentMinute());

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        // Al apagar se escribe también el minuto abierto: ya no llegarán más peticiones a este proceso.
        Flush(DateTimeOffset.MaxValue);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_flushEvery);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                Flush();
            }
            // Una falla al escribir la observación no puede tumbar la puerta de entrada (un servicio en segundo plano que lanza apaga el host).
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // Sin registro a propósito (CA-11): se vuelve a intentar en la siguiente vuelta.
            }
        }
    }

    private void Flush(DateTimeOffset before)
    {
        KeyValuePair<(DateTimeOffset Minute, string Result, string Route), long>[] closed;
        lock (_gate)
        {
            closed = [.. _counts.Where(entry => entry.Key.Minute < before)];
            foreach (var entry in closed)
            {
                _counts.Remove(entry.Key);
            }
        }

        if (!_logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        foreach (var ((minute, result, route), count) in closed)
        {
            var text = minute.ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture);
            LogObservation(_logger, result, route, count, text);
        }
    }

    private DateTimeOffset CurrentMinute()
    {
        var now = _clock.GetUtcNow().ToUniversalTime();
        return new DateTimeOffset(now.Ticks - (now.Ticks % TimeSpan.TicksPerMinute), TimeSpan.Zero);
    }

    [LoggerMessage(EventId = 6501, EventName = "appcheck_observacion", Level = LogLevel.Information, Message = "appcheck_observacion {resultado} {ruta} {cantidad} {minuto}")]
    private static partial void LogObservation(ILogger logger, string resultado, string ruta, long cantidad, string minuto);
}
