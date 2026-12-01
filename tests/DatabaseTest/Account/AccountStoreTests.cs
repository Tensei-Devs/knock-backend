extern alias identity;
using AwesomeAssertions;
using identity::Knock.Identity.Api.Modules.Account.Data;
using identity::Knock.Identity.Api.Modules.Account.Domain;
using identity::Knock.Identity.Api.Modules.Sesiones.Services;
using Knock.Hosting.Data;
using Knock.IntegrationTest.Support;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.DatabaseTest;

/// <summary>Spec 039: consultas y cambios de estado de <c>AccountStore</c> contra una base real (corre solo en CI con Docker).</summary>
public sealed class AccountStoreTests
{
    private static readonly DateTime _now = new(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task FindBySubAndPhoneHash_ReturnTheStoredAccount_AndNothingForUnknownValues_CA_009_05()
    {
        await using var harness = await Harness.StartAsync();
        var id = await harness.AddUserAsync("sub-1", [1, 2, 3]);

        var found = await harness.Store.FindBySubAsync("sub-1", CancellationToken.None);

        found!.Id.Should().Be(id);
        found.State.Should().Be(AccountStates.Active);
        found.DeleteAt.Should().BeNull();
        (await harness.Store.FindBySubAsync("nadie", CancellationToken.None)).Should().BeNull();
        (await harness.Store.PhoneHashExistsAsync([1, 2, 3], CancellationToken.None)).Should().BeTrue();
        (await harness.Store.PhoneHashExistsAsync([9], CancellationToken.None)).Should().BeFalse();
    }

    [Fact]
    public async Task ScheduleAndCancelDeletion_OnlyChangeAccountsInTheExpectedState()
    {
        await using var harness = await Harness.StartAsync();
        var id = await harness.AddUserAsync("sub-1", [1]);
        var deleteAt = _now.AddDays(30);

        (await harness.Store.CancelDeletionAsync(id, _now, CancellationToken.None)).Should().BeFalse();
        (await harness.Store.ScheduleDeletionAsync(id, deleteAt, _now, CancellationToken.None)).Should().BeTrue();
        (await harness.Store.ScheduleDeletionAsync(id, deleteAt, _now, CancellationToken.None)).Should().BeFalse();
        (await harness.Store.FindBySubAsync("sub-1", CancellationToken.None))!.DeleteAt.Should().Be(deleteAt);
        (await harness.Store.CancelDeletionAsync(id, deleteAt.AddSeconds(1), CancellationToken.None)).Should().BeFalse("el plazo ya venció");
        (await harness.Store.CancelDeletionAsync(id, _now, CancellationToken.None)).Should().BeTrue();
        (await harness.Store.FindBySubAsync("sub-1", CancellationToken.None))!.State.Should().Be(AccountStates.Active);
    }

    [Fact]
    public async Task Export_StartsOnce_RecordsTheLastFile_AndCanBeCleared()
    {
        await using var harness = await Harness.StartAsync();
        var id = await harness.AddUserAsync("sub-1", [1]);

        (await harness.Store.TryStartExportAsync(id, _now, CancellationToken.None)).Should().Be(ExportStartOutcome.Started);
        (await harness.Store.TryStartExportAsync(id, _now, CancellationToken.None)).Should().Be(ExportStartOutcome.AlreadyInProgress);
        await harness.Store.SetLastExportAsync(id, "export/a.json", _now, CancellationToken.None);

        var status = await harness.Store.FindExportStatusAsync("sub-1", CancellationToken.None);
        status.Should().Be(new ExportStatus(true, "export/a.json", _now));

        await harness.Store.ClearExportAsync(id, CancellationToken.None);
        (await harness.Store.FindExportStatusAsync("sub-1", CancellationToken.None))!.InProgress.Should().BeFalse();
        (await harness.Store.FindExportStatusAsync("nadie", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Recovery_IsCreatedOnceWhileOpen_AndExpiresOnlyForThatCreationSecond()
    {
        await using var harness = await Harness.StartAsync();
        var id = await harness.AddUserAsync("sub-1", [1]);
        var request = new RecoveryCase(id, new ProtectedPhone([4, 5], 1), new PhoneHash([6], 1), "perdida", _now);
        var second = new DateTimeOffset(_now).ToUnixTimeSeconds();

        (await harness.Store.CreateRecoveryCaseIfNoneOpenAsync(request, CancellationToken.None)).Should().BeTrue();
        (await harness.Store.CreateRecoveryCaseIfNoneOpenAsync(request, CancellationToken.None)).Should().BeFalse();
        (await harness.Store.ExpireRecoveryAsync(id, second + 60, _now, CancellationToken.None)).Should().BeFalse();
        (await harness.Store.ExpireRecoveryAsync(id, second, _now, CancellationToken.None)).Should().BeTrue();
        (await harness.Store.CreateRecoveryCaseIfNoneOpenAsync(request, CancellationToken.None)).Should().BeTrue("el caso anterior ya venció");
    }

    [Fact]
    public async Task OtherOpenSessions_ExcludeTheCurrentRevokedAndExpiredOnes()
    {
        await using var harness = await Harness.StartAsync();
        var user = ObjectId.GenerateNewId();
        var current = ObjectId.GenerateNewId();
        var open = ObjectId.GenerateNewId();
        await harness.Store.Sessions.InsertManyAsync(
        [
            Session(current, user, revoked: false, _now.AddDays(1)),
            Session(open, user, revoked: false, _now.AddDays(1)),
            Session(ObjectId.GenerateNewId(), user, revoked: true, _now.AddDays(1)),
            Session(ObjectId.GenerateNewId(), user, revoked: false, _now.AddDays(-1)),
        ]);

        var ids = await harness.Store.FindOtherOpenSessionIdsAsync(user.ToString(), current.ToString(), _now, CancellationToken.None);

        ids.Should().Equal(open.ToString());
    }

    private static BsonDocument Session(ObjectId id, ObjectId user, bool revoked, DateTime expiresAt) =>
        new() { { "_id", id }, { "usuarioId", user }, { "revocada", revoked }, { "venceEn", new BsonDateTime(expiresAt) } };

    private sealed class Harness : IAsyncDisposable
    {
        private readonly MongoClient _client;
        private readonly string _name;

        private Harness(MongoClient client, string name, AccountStore store)
        {
            _client = client;
            _name = name;
            Store = store;
        }

        public AccountStore Store { get; }

        public static async Task<Harness> StartAsync()
        {
            var fixture = await DocumentDbFixture.SharedAsync();
            var client = new MongoClient(fixture.ConnectionString);
            var name = "account_" + Guid.NewGuid().ToString("N");
            return new Harness(client, name, new AccountStore(client.GetDatabase(name), client, Options.Create(new KnockMongoOptions())));
        }

        public async Task<string> AddUserAsync(string sub, byte[] phoneHash)
        {
            var id = ObjectId.GenerateNewId();
            await Store.Users.InsertOneAsync(new BsonDocument
            {
                { "_id", id },
                { "sub", sub },
                { "estado", AccountStates.Active },
                { "esTecnico", false },
                { "celularHash", new BsonBinaryData(phoneHash) },
                { "version", 1 },
            });
            return id.ToString();
        }

        public async ValueTask DisposeAsync()
        {
            await _client.DropDatabaseAsync(_name);
            _client.Dispose();
        }
    }
}
