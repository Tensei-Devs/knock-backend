using AwesomeAssertions;
using Knock.Identity.Api.Hosting.Procesos.TareasProgramadas;
using Knock.Identity.Api.Modules.Account.Data;
using Knock.Identity.Api.Modules.Account.Services;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>
/// Spec 054 (TAR-01, CA-E01) y spec 039 (ELI-02 y ELI-03, CA-E02 y CA-E03): la tarea <c>VerificarEliminaciones</c> confirma cada servicio solo con su verificación, reenvía <c>CuentaEliminada</c> a lo pendiente sin límite de
/// intentos y deja la cuenta <c>eliminada</c> únicamente cuando los tres confirmaron. Sin MongoDB.
/// </summary>
public sealed class Spec039VerificarEliminacionesTests
{
    private const string _userId = "665f1b2c3d4e5f6071829304";
    private const string _sub = "0a1b2c3d-0000-8000-8000-000000000001";

    private static readonly DateTime _start = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    private sealed class Rig
    {
        public Rig(string state = "eliminando")
        {
            Store.Accounts.Add(new AccountSnapshot(_userId, _sub, state, false, [1, 2, 3], null));
            Eliminations.StartAsync(_sub, _start, CancellationToken.None).GetAwaiter().GetResult();
            Handler = new VerificarEliminacionesHandler(Eliminations, Store, Market, Messaging, Firebase, Outbox, Clock, Logs);
        }

        public FakeAccountStore Store { get; } = new();

        public FakeEliminaciones Eliminations { get; } = new();

        public Spec039Market Market { get; } = new() { DeletionPending = true };

        public FakeMessagingDeletion Messaging { get; } = new() { Pending = true };

        public FakeFirebase Firebase { get; } = new();

        public Spec039Outbox Outbox { get; } = new();

        public Spec039Clock Clock { get; } = new(new DateTimeOffset(_start));

        public RecordingLogger<VerificarEliminacionesHandler> Logs { get; } = new();

        public VerificarEliminacionesHandler Handler { get; }

        public Task RunAfterAsync(TimeSpan time)
        {
            Clock.Now = new DateTimeOffset(_start + time);
            return Handler.HandleAsync(new TareaReservada(ObjectId.GenerateNewId(), AccountOutbox.DeletionCheckTask, "recurrente:1", "r", 0), CancellationToken.None);
        }
    }

    [Fact]
    public async Task OnlyWhenTheThreeServicesConfirmDoesTheAccountBecomeDeleted_CA_039_E02()
    {
        var rig = new Rig();

        await rig.RunAfterAsync(TimeSpan.FromMinutes(15));
        rig.Store.Accounts.Single().State.Should().Be("eliminando", "Mercado y Mensajería siguen con datos");
        rig.Eliminations.Service(_sub, "identidad").Confirmed.Should().BeTrue();
        rig.Store.PhonesRemoved.Should().Equal(_userId);

        rig.Market.DeletionPending = false;
        await rig.RunAfterAsync(TimeSpan.FromMinutes(30));
        rig.Store.Accounts.Single().State.Should().Be("eliminando", "falta Mensajería");

        rig.Messaging.Pending = false;
        await rig.RunAfterAsync(TimeSpan.FromMinutes(45));
        rig.Store.Accounts.Single().State.Should().Be("eliminada");
        rig.Eliminations.IsDone(_sub).Should().BeTrue();
    }

    [Fact]
    public async Task AServiceStillHoldingData_IsNotConfirmed_AndItsEventIsSentAgainWithANewNumber_CA_039_E03_CA_054_E01()
    {
        var rig = new Rig();
        rig.Messaging.Pending = false;

        await rig.RunAfterAsync(TimeSpan.FromMinutes(15));
        await rig.RunAfterAsync(TimeSpan.FromMinutes(30));

        rig.Eliminations.Service(_sub, "mercado").Confirmed.Should().BeFalse();
        rig.Eliminations.Service(_sub, "mensajeria").Confirmed.Should().BeTrue();
        rig.Outbox.AccountDeletedEvents.Should().Equal([(_sub, "market", 2), (_sub, "market", 3)], "solo se reenvía a lo pendiente, con otro número cada vez");
        rig.Outbox.DeletionChecks.Should().HaveCount(2, "mientras falte alguno se programa la siguiente corrida");
    }

    [Fact]
    public async Task AServiceThatDoesNotAnswer_StaysPending_AndCompletesOnceItAnswersExactlyOnce_CA_054_E01()
    {
        var rig = new Rig();
        rig.Market.DeletionPending = false;
        rig.Messaging.Down = true;

        await rig.RunAfterAsync(TimeSpan.FromMinutes(15));
        await rig.RunAfterAsync(TimeSpan.FromMinutes(30));
        rig.Messaging.Down = false;
        rig.Messaging.Pending = false;
        await rig.RunAfterAsync(TimeSpan.FromMinutes(45));
        await rig.RunAfterAsync(TimeSpan.FromMinutes(60));

        rig.Store.Accounts.Single().State.Should().Be("eliminada");
        rig.Outbox.AccountDeletedEvents.Where(e => e.Destination == "market").Should().BeEmpty("Mercado ya había confirmado");
        rig.Eliminations.IsDone(_sub).Should().BeTrue();
    }

    [Fact]
    public async Task TheWaitBetweenSendsGrowsFrom5SecondsToOneHourWithoutAnAttemptLimit_CA_039_E02()
    {
        VerificarEliminacionesHandler.Wait(1).Should().Be(TimeSpan.FromSeconds(5));
        VerificarEliminacionesHandler.Wait(2).Should().Be(TimeSpan.FromSeconds(30));
        VerificarEliminacionesHandler.Wait(4).Should().Be(TimeSpan.FromMinutes(10));
        VerificarEliminacionesHandler.Wait(5).Should().Be(TimeSpan.FromHours(1));
        VerificarEliminacionesHandler.Wait(500).Should().Be(TimeSpan.FromHours(1));

        var rig = new Rig();
        for (var minutes = 15; minutes <= 15 * 12; minutes += 15)
        {
            await rig.RunAfterAsync(TimeSpan.FromMinutes(minutes));
        }

        rig.Eliminations.Service(_sub, "mercado").Attempts.Should().BeGreaterThan(5, "no hay límite de intentos mientras la cuenta siga eliminando");
    }

    [Fact]
    public async Task After24HoursWithAServicePending_LeavesOneErrorWithoutPersonalDataAndNeverRepeatsIt_CA_039_E02()
    {
        var rig = new Rig();
        rig.Market.DeletionPending = false;

        await rig.RunAfterAsync(TimeSpan.FromHours(25));
        await rig.RunAfterAsync(TimeSpan.FromHours(26));

        var errors = rig.Logs.Entries.Where(e => e.Level == LogLevel.Error).ToList();
        errors.Should().ContainSingle();
        errors[0].Message.Should().Contain("mensajeria").And.NotContain(_sub).And.NotContain(_userId);
    }

    [Fact]
    public async Task TheCompleteDeletionRemovesTheFirebaseUserBeforeThePhoneAndIsNotCompletedEarlier_CA_039_E07()
    {
        var rig = new Rig();

        await rig.RunAfterAsync(TimeSpan.FromMinutes(15));

        rig.Firebase.Calls.Should().Equal(_sub);
        rig.Store.PhonesRemoved.Should().Equal(_userId);
        rig.Store.Accounts.Single().State.Should().Be("eliminando", "la eliminación no se completa antes de que Mercado y Mensajería confirmen");
    }

    [Fact]
    public async Task WhenFirebaseIsNotConfirmedTheEncryptedPhoneIsKept_CA_039_E08()
    {
        var rig = new Rig();
        rig.Firebase.Result = false;

        await rig.RunAfterAsync(TimeSpan.FromMinutes(15));

        rig.Store.PhonesRemoved.Should().BeEmpty("el celular cifrado se conserva hasta confirmar el borrado externo");
        rig.Eliminations.Service(_sub, "identidad").Confirmed.Should().BeFalse();

        rig.Firebase.Result = true;
        await rig.RunAfterAsync(TimeSpan.FromMinutes(30));
        rig.Store.PhonesRemoved.Should().Equal(_userId);
    }

    [Fact]
    public async Task ARecordWhoseAccountWasNeverDeleted_IsDiscarded_CA_054_E01()
    {
        var rig = new Rig(state: "activa");

        await rig.RunAfterAsync(TimeSpan.FromMinutes(15));

        rig.Eliminations.Records.Should().BeEmpty();
        rig.Outbox.AccountDeletedEvents.Should().BeEmpty();
    }

    internal sealed class FakeMessagingDeletion : IMessagingDeletion
    {
        public bool Pending { get; set; }

        public bool Down { get; set; }

        public Task<bool> IsDeletionPendingAsync(string sub, CancellationToken cancellationToken) =>
            Down ? throw new InvalidOperationException("messaging down") : Task.FromResult(Pending);
    }

    internal sealed class FakeFirebase : IFirebaseAccountEraser
    {
        public bool Result { get; set; } = true;

        public bool IsAvailable { get; set; } = true;

        public List<string> Calls { get; } = [];

        public Task<bool> EraseAsync(AccountSnapshot account, CancellationToken cancellationToken)
        {
            Calls.Add(account.Sub);
            return Task.FromResult(Result);
        }
    }

    internal sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
