using AwesomeAssertions;
using Knock.Market.Api.Common.Accounts;
using Knock.Market.Api.Modules.Requests.Data;
using Knock.Market.Api.Modules.Requests.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Knock.UnitTest.Requests;

/// <summary>
/// Spec 020 (enmienda del 2026-11-29): el barrido de cuentas eliminadas reintenta el borrado pendiente hasta lograrlo y, cumplidos 365 días, disocia el historial con un seudónimo al azar
/// y borra el registro de la cuenta. Dobles en memoria y reloj fijo.
/// </summary>
public sealed class Spec020BarridoDeCuentasEliminadasTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Sweep_RetriesAPendingErasure_AndMarksItDone_CA_020_E07()
    {
        var harness = new Harness();
        harness.Store.Add("persona", _now.UtcDateTime.AddHours(-1));

        await harness.Sweeper.SweepAsync(CancellationToken.None);

        harness.Erased.Should().Equal("persona");
        harness.Store.Records["persona"].ErasedAt.Should().Be(_now.UtcDateTime);
    }

    [Fact]
    public async Task Sweep_WhenOneAccountFails_KeepsItPendingAndStillProcessesTheOthers_CA_020_E07()
    {
        var harness = new Harness { Failing = "rota" };
        harness.Store.Add("rota", _now.UtcDateTime.AddHours(-2));
        harness.Store.Add("sana", _now.UtcDateTime.AddHours(-1));

        await harness.Sweeper.SweepAsync(CancellationToken.None);

        harness.Store.Records["rota"].ErasedAt.Should().BeNull();
        harness.Store.Records["sana"].ErasedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Sweep_BeforeTheRetentionEnds_DoesNotDissociate_CA_020_E08()
    {
        var harness = new Harness();
        harness.Store.Add("persona", _now.UtcDateTime.AddDays(-364), erased: true);

        await harness.Sweeper.SweepAsync(CancellationToken.None);

        harness.Dissociator.Calls.Should().BeEmpty();
        harness.Store.Records.Should().ContainKey("persona");
    }

    [Fact]
    public async Task Sweep_After365Days_DissociatesWithARandomPseudonymAndForgetsTheAccount_CA_020_E08()
    {
        var harness = new Harness();
        harness.Store.Add("persona", _now.UtcDateTime.AddDays(-365), erased: true);

        await harness.Sweeper.SweepAsync(CancellationToken.None);

        var call = harness.Dissociator.Calls.Should().ContainSingle().Subject;
        call.Person.Should().Be("persona");
        call.Pseudonym.Should().StartWith("eliminada-").And.NotContain("persona");
        harness.Store.Records.Should().BeEmpty();
    }

    [Fact]
    public async Task Sweep_WhenDissociationFails_KeepsTheRecordAndReusesTheSamePseudonym_CA_020_E09()
    {
        var harness = new Harness();
        harness.Store.Add("persona", _now.UtcDateTime.AddDays(-400), erased: true);
        harness.Dissociator.Fail = true;

        await harness.Sweeper.SweepAsync(CancellationToken.None);
        harness.Store.Records.Should().ContainKey("persona");
        harness.Dissociator.Fail = false;
        await harness.Sweeper.SweepAsync(CancellationToken.None);

        harness.Dissociator.Calls.Select(x => x.Pseudonym).Distinct().Should().ContainSingle();
        harness.Store.Records.Should().BeEmpty();
    }

    [Fact]
    public async Task Sweep_NeverDissociatesWhileTheErasureIsPending_CA_020_E09()
    {
        var harness = new Harness { Failing = "persona" };
        harness.Store.Add("persona", _now.UtcDateTime.AddDays(-400));

        await harness.Sweeper.SweepAsync(CancellationToken.None);

        harness.Dissociator.Calls.Should().BeEmpty();
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class Harness
    {
        public Harness()
        {
            Sweeper = new DeletedAccountsSweeper(
                Store,
                (person, _) =>
                {
                    if (person == Failing)
                    {
                        throw new IOException("Blob storage is unavailable.");
                    }

                    Erased.Add(person);
                    return Task.CompletedTask;
                },
                [Dissociator],
                new FixedClock(),
                NullLogger<DeletedAccountsSweeper>.Instance);
        }

        public string? Failing { get; init; }

        public List<string> Erased { get; } = [];

        public FakeStore Store { get; } = new();

        public FakeDissociator Dissociator { get; } = new();

        public DeletedAccountsSweeper Sweeper { get; }
    }

    private sealed class FakeDissociator : IAccountEraser
    {
        public bool Fail { get; set; }

        public List<(string Person, string Pseudonym)> Calls { get; } = [];

        public Task EraseAsync(string sub, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> HasDataAsync(string sub, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task DissociateAsync(string sub, string pseudonym, CancellationToken cancellationToken)
        {
            Calls.Add((sub, pseudonym));
            return Fail ? throw new TimeoutException("Simulated database failure.") : Task.CompletedTask;
        }
    }

    private sealed class FakeStore : IDeletedAccountStore
    {
        public Dictionary<string, DeletedAccount> Records { get; } = [];

        public void Add(string person, DateTime deletedAt, bool erased = false) =>
            Records[person] = new DeletedAccount(person, deletedAt, erased ? deletedAt : null, null);

        public Task RegisterAsync(string sub, DateTime now, CancellationToken cancellationToken)
        {
            Records.TryAdd(sub, new DeletedAccount(sub, now, null, null));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<DeletedAccount>> PendingErasureAsync(int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DeletedAccount>>([.. Records.Values.Where(x => x.ErasedAt is null).OrderBy(x => x.DeletedAt).Take(limit)]);

        public Task<IReadOnlyList<DeletedAccount>> DueForDissociationAsync(DateTime deletedBefore, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DeletedAccount>>([.. Records.Values.Where(x => x.ErasedAt is not null && x.DeletedAt <= deletedBefore).Take(limit)]);

        public Task MarkAttemptAsync(string sub, DateTime now, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task MarkErasedAsync(string sub, DateTime now, CancellationToken cancellationToken)
        {
            Records[sub] = Records[sub] with { ErasedAt = now };
            return Task.CompletedTask;
        }

        public Task<string> PseudonymAsync(string sub, string candidate, CancellationToken cancellationToken)
        {
            Records[sub] = Records[sub] with { Pseudonym = Records[sub].Pseudonym ?? candidate };
            return Task.FromResult(Records[sub].Pseudonym!);
        }

        public Task ForgetAsync(string sub, CancellationToken cancellationToken)
        {
            Records.Remove(sub);
            return Task.CompletedTask;
        }
    }
}
