using Knock.Identity.Api.Modules.Account.Data;

namespace Knock.UnitTest.Identity;

/// <summary>Registro de eliminaciones en memoria para las pruebas de unidad (spec 039, ELI-02).</summary>
internal sealed class FakeEliminaciones : IEliminacionesStore
{
    private readonly Dictionary<string, Record> _records = new(StringComparer.Ordinal);

    public List<string> Records => [.. _records.Keys];

    public Task StartAsync(string sub, DateTime now, CancellationToken cancellationToken)
    {
        if (!_records.ContainsKey(sub))
        {
            _records[sub] = new Record(now, ServiciosDeEliminacion.All.ToDictionary(
                service => service,
                service => service == ServiciosDeEliminacion.Identity ? new ServicioDeEliminacion(false, 0, null) : new ServicioDeEliminacion(false, 1, now),
                StringComparer.Ordinal));
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EliminacionDeCuenta>> ListInProgressAsync(int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<EliminacionDeCuenta>>(
            [.. _records.Where(r => !r.Value.Done).Take(limit).Select(r => new EliminacionDeCuenta(r.Key, r.Value.StartedAt, r.Value.ErrorLogged, new Dictionary<string, ServicioDeEliminacion>(r.Value.Services)))]);

    public Task ConfirmAsync(string sub, string service, DateTime now, CancellationToken cancellationToken)
    {
        _records[sub].Services[service] = _records[sub].Services[service] with { Confirmed = true };
        return Task.CompletedTask;
    }

    public Task RecordAttemptAsync(string sub, string service, DateTime now, CancellationToken cancellationToken)
    {
        var current = _records[sub].Services[service];
        _records[sub].Services[service] = current with { Attempts = current.Attempts + 1, LastAttemptAt = now };
        return Task.CompletedTask;
    }

    public Task MarkErrorLoggedAsync(string sub, CancellationToken cancellationToken)
    {
        _records[sub].ErrorLogged = true;
        return Task.CompletedTask;
    }

    public Task CompleteAsync(string sub, DateTime now, CancellationToken cancellationToken)
    {
        _records[sub].Done = true;
        return Task.CompletedTask;
    }

    public Task DiscardAsync(string sub, CancellationToken cancellationToken)
    {
        _records.Remove(sub);
        return Task.CompletedTask;
    }

    public bool IsDone(string sub) => _records.TryGetValue(sub, out var record) && record.Done;

    public ServicioDeEliminacion Service(string sub, string service) => _records[sub].Services[service];

    private sealed class Record(DateTime startedAt, Dictionary<string, ServicioDeEliminacion> services)
    {
        public DateTime StartedAt { get; } = startedAt;

        public Dictionary<string, ServicioDeEliminacion> Services { get; } = services;

        public bool ErrorLogged { get; set; }

        public bool Done { get; set; }
    }
}
