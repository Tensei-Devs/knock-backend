using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace Knock.TestKit;

/// <summary>Escucha el contador <c>knock.appcheck.requests</c> de un host concreto.</summary>
internal sealed class AppCheckMetrics : IDisposable
{
    private readonly MeterListener _listener = new();

    public AppCheckMetrics(IMeterFactory factory)
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Name == "knock.appcheck.requests" && ReferenceEquals(instrument.Meter.Scope, factory))
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            var copy = new Dictionary<string, object?>();
            foreach (var tag in tags)
            {
                copy[tag.Key] = tag.Value;
            }

            Measurements.Enqueue((value, copy));
        });
        _listener.Start();
    }

    public ConcurrentQueue<(long Value, Dictionary<string, object?> Tags)> Measurements { get; } = new();

    public IReadOnlyList<string> Results => [.. Measurements.Select(m => (string)m.Tags["resultado"]!)];

    public void Dispose() => _listener.Dispose();
}
