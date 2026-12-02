using AwesomeAssertions;
using Knock.Identity.Api.Common.Crypto;
using Knock.Identity.Api.Modules.Account.Data;
using Knock.Identity.Api.Modules.Account.Services;
using Knock.Identity.Api.Modules.Sesiones.Services;
using Knock.Identity.Api.Modules.Usuarios.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>
/// Spec 039, enmiendas «borrado en Firebase Authentication», «UID exacto» y «umbral de UID» (CA-E07 a CA-E20): el UID de Firebase de cada token verificado se guarda cifrado sin tope duro, se poda solo lo que Firebase confirma que ya no
/// existe, y la eliminación borra cada UID guardado (nunca por celular) o, en cuentas anteriores, solo al usuario cuyo <c>Derive(uid)</c> es el <c>sub</c>. Sin Firebase real ni MongoDB; solo datos ficticios.
/// </summary>
public sealed class Spec039FirebaseUidTests
{
    private const string _userId = "665f1b2c3d4e5f6071829304";
    private const string _phone = "+525512345678";
    private const string _ownUid = "uid-propio-0001";

    private static readonly string _sub = UserIdDerivation.Derive(_ownUid).ToString("D");

    private sealed class Rig
    {
        public Rig()
        {
            Store.Accounts.Add(new AccountSnapshot(_userId, _sub, "eliminando", false, [1, 2, 3], null));
            Registry = new FirebaseUidRegistry(Store, Cipher, Users, Logs);
            Eraser = new FirebaseAccountEraser(Store, Cipher, new PhoneProtector(PhoneProtectionTestKeys.Keys()), Users, EraserLogs);
        }

        public FakeAccountStore Store { get; } = new();

        public FieldCipher Cipher { get; } = NewCipher();

        private static FieldCipher NewCipher()
        {
            var options = new FieldEncryptionOptions { ActiveVersion = "1" };
            options.Keys["1"] = Convert.ToBase64String(PhoneProtectionTestKeys.Bytes(7));
            return new FieldCipher(Options.Create(options));
        }


        public FakeFirebaseUsers Users { get; } = new();

        public Spec039VerificarEliminacionesTests.RecordingLogger<FirebaseUidRegistry> Logs { get; } = new();

        public Spec039VerificarEliminacionesTests.RecordingLogger<FirebaseAccountEraser> EraserLogs { get; } = new();

        public FirebaseUidRegistry Registry { get; }

        public FirebaseAccountEraser Eraser { get; }

        public AccountSnapshot Account => Store.Accounts.Single();

        public async Task<List<string>> StoredUidsAsync() =>
            [.. (await Store.ReadFirebaseUidsAsync(_userId, CancellationToken.None)).Select(sealedUid => FirebaseUidCrypto.Open(Cipher, _userId, sealedUid))];

        public async Task SeedAsync(params string[] uids)
        {
            foreach (var uid in uids)
            {
                Users.Existing.Add(uid);
                await Store.PushFirebaseUidAsync(_userId, FirebaseUidCrypto.Seal(Cipher, _userId, uid), CancellationToken.None);
            }
        }
    }

    internal sealed class FakeFirebaseUsers : IFirebaseUsers
    {
        public HashSet<string> Existing { get; } = [];

        public List<string> Deleted { get; } = [];

        public Dictionary<string, string> UidByPhone { get; } = [];

        public bool Configured { get; set; } = true;

        public bool Down { get; set; }

        public bool Forbidden { get; set; }

        public bool IsConfigured => Configured;

        public Task<bool> ExistsAsync(string uid, CancellationToken cancellationToken) => Down ? throw new FirebaseUsersException() : Task.FromResult(Existing.Contains(uid));

        public Task DeleteAsync(string uid, CancellationToken cancellationToken)
        {
            if (Down || Forbidden)
            {
                throw new FirebaseUsersException(Forbidden);
            }

            Existing.Remove(uid);
            Deleted.Add(uid);
            return Task.CompletedTask;
        }

        public Task<string?> FindUidByPhoneAsync(string phoneNumber, CancellationToken cancellationToken)
        {
            if (Down)
            {
                throw new FirebaseUsersException();
            }

            return Task.FromResult(UidByPhone.GetValueOrDefault(phoneNumber));
        }
    }

    [Fact]
    public async Task EachVerifiedUid_IsStoredEncryptedAndARepeatedOneIsNotAddedAgain_CA_039_E13()
    {
        var rig = new Rig();

        await rig.Registry.RememberAsync(_userId, _sub, _ownUid, CancellationToken.None);
        await rig.Registry.RememberAsync(_userId, _sub, _ownUid, CancellationToken.None);

        (await rig.StoredUidsAsync()).Should().Equal(_ownUid);
        (await rig.Store.ReadFirebaseUidsAsync(_userId, CancellationToken.None)).Should().ContainSingle().Which.Should().NotContain(_ownUid, "se guarda cifrado");
    }

    [Fact]
    public async Task SixLiveUids_AreAllKeptWhenALoginBringsANewOne_AndTheDeletionRemovesAllSeven_CA_039_E17()
    {
        var rig = new Rig();
        await rig.SeedAsync("uid-1", "uid-2", "uid-3", "uid-4", "uid-5", "uid-6");

        await rig.Registry.RememberAsync(_userId, _sub, "uid-7", CancellationToken.None);
        rig.Users.Existing.Add("uid-7");

        (await rig.StoredUidsAsync()).Should().Equal("uid-1", "uid-2", "uid-3", "uid-4", "uid-5", "uid-6", "uid-7");
        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeTrue();
        rig.Users.Deleted.Should().BeEquivalentTo("uid-1", "uid-2", "uid-3", "uid-4", "uid-5", "uid-6", "uid-7");
    }

    [Fact]
    public async Task FiveUidsOfWhichTwoNoLongerExist_OnlyThoseTwoAreDiscarded_CA_039_E18()
    {
        var rig = new Rig();
        await rig.SeedAsync("uid-1", "uid-2", "uid-3", "uid-4", "uid-5");
        rig.Users.Existing.Remove("uid-2");
        rig.Users.Existing.Remove("uid-4");

        await rig.Registry.RememberAsync(_userId, _sub, "uid-6", CancellationToken.None);

        (await rig.StoredUidsAsync()).Should().Equal("uid-1", "uid-3", "uid-5", "uid-6");
    }

    [Fact]
    public async Task TwentyLiveUids_StoreTheNewOneDiscardNothingAndLeaveTheWarning_CA_039_E19()
    {
        var rig = new Rig();
        await rig.SeedAsync([.. Enumerable.Range(1, 20).Select(i => $"uid-{i}")]);

        await rig.Registry.RememberAsync(_userId, _sub, "uid-21", CancellationToken.None);

        (await rig.StoredUidsAsync()).Should().HaveCount(21).And.Contain("uid-21");
        var warning = rig.Logs.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning).Which.Message;
        warning.Should().Contain("firebase_uids_en_tope").And.NotContain("uid-");
    }

    [Fact]
    public async Task WhenFirebaseFailsWhilePruning_NothingIsDiscardedAndTheNewUidIsStored_CA_039_E20()
    {
        var rig = new Rig();
        await rig.SeedAsync("uid-1", "uid-2", "uid-3", "uid-4", "uid-5");
        rig.Users.Existing.Clear();
        rig.Users.Down = true;

        await rig.Registry.RememberAsync(_userId, _sub, "uid-6", CancellationToken.None);

        (await rig.StoredUidsAsync()).Should().Equal("uid-1", "uid-2", "uid-3", "uid-4", "uid-5", "uid-6");
        rig.Users.Down = false;
        await rig.Registry.RememberAsync(_userId, _sub, "uid-7", CancellationToken.None);
        // La poda se reintenta en el siguiente inicio de sesión y ahora sí quita los que Firebase ya no tiene.
        (await rig.StoredUidsAsync()).Should().Equal("uid-7");
    }

    [Fact]
    public async Task TheDeletionUsesTheStoredUidEvenIfThePhoneNoLongerMatchesAndRetriesUseTheSameOnes_CA_039_E12_CA_039_E13()
    {
        var rig = new Rig();
        await rig.SeedAsync(_ownUid);
        var reassigned = rig.Store.PhoneCiphertexts;
        reassigned[_userId] = (new byte[40], 1);
        rig.Users.UidByPhone[_phone] = "uid-de-otra-persona";
        rig.Users.Existing.Add("uid-de-otra-persona");
        rig.Users.Down = true;

        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeFalse("un fallo deja la cuenta eliminando");
        rig.Users.Down = false;
        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeTrue();
        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeTrue("un usuario que ya no existe se da por borrado (CA-E09)");

        rig.Users.Deleted.Should().Equal(_ownUid, _ownUid);
        rig.Users.Existing.Should().Contain("uid-de-otra-persona", "el usuario nuevo con el número reasignado nunca se borra");
    }

    [Fact]
    public async Task AUidThatNoLongerExistsInFirebase_IsTreatedAsDeletedWithoutError_CA_039_E09()
    {
        var rig = new Rig();
        await rig.SeedAsync(_ownUid);
        rig.Users.Existing.Clear();

        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeTrue();
        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeTrue("repetirlo tampoco falla");
    }

    [Fact]
    public async Task AnOlderAccountWithoutUid_DeletesTheUserFoundByPhoneOnlyWhenDeriveMatchesTheSub_CA_039_E14()
    {
        var rig = new Rig();
        var phones = new PhoneProtector(PhoneProtectionTestKeys.Keys());
        var protectedPhone = phones.Protect(_phone, _userId);
        rig.Store.PhoneCiphertexts[_userId] = (protectedPhone.Ciphertext, protectedPhone.KeyVersion);
        rig.Users.UidByPhone[_phone] = _ownUid;
        rig.Users.Existing.Add(_ownUid);

        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeTrue();

        rig.Users.Deleted.Should().Equal(_ownUid);
    }

    [Fact]
    public async Task AnOlderAccountWhoseNumberWasReassigned_DeletesNothingAndLeavesTheNoMatchWarning_CA_039_E12_CA_039_E14()
    {
        var rig = new Rig();
        var phones = new PhoneProtector(PhoneProtectionTestKeys.Keys());
        var protectedPhone = phones.Protect(_phone, _userId);
        rig.Store.PhoneCiphertexts[_userId] = (protectedPhone.Ciphertext, protectedPhone.KeyVersion);
        rig.Users.UidByPhone[_phone] = "uid-de-otra-persona";
        rig.Users.Existing.Add("uid-de-otra-persona");

        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeTrue("el paso se da por resuelto para no bloquear la eliminación");

        rig.Users.Deleted.Should().BeEmpty();
        var warning = rig.EraserLogs.Entries.Should().ContainSingle(e => e.Level == LogLevel.Warning).Which.Message;
        warning.Should().Contain("firebase_sin_coincidencia").And.NotContain(_phone).And.NotContain("uid-de-otra-persona").And.NotContain(_ownUid);
    }

    [Fact]
    public async Task APermissionDenial_IsLoggedAsAnErrorWithoutPersonalDataAndTheAccountStaysPending_CA_039_E08()
    {
        var rig = new Rig();
        await rig.SeedAsync(_ownUid);
        rig.Users.Forbidden = true;

        (await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None)).Should().BeFalse();

        var error = rig.EraserLogs.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error).Which.Message;
        error.Should().Contain("403").And.NotContain(_ownUid).And.NotContain(_phone);
    }

    [Fact]
    public async Task WithoutTheServiceAccount_TheCompleteDeletionDoesNotStartAndNothingIsErased_CA_039_E11()
    {
        var store = new FakeAccountStore();
        store.Accounts.Add(new AccountSnapshot(_userId, _sub, "activa", false, [1], null));
        var trust = new Spec039EliminarCuentaTests.FakeTrust();
        var eliminations = new FakeEliminaciones();
        var firebase = new Spec039VerificarEliminacionesTests.FakeFirebase { IsAvailable = false };
        var erasure = new AccountErasureService(store, trust, new Spec039Outbox(), eliminations, new Spec039Cancelled(), firebase);

        var act = () => erasure.ExecuteAsync(store.Accounts.Single(), immediate: true, DateTime.UtcNow, CancellationToken.None);

        var error = (await act.Should().ThrowAsync<Knock.Identity.Api.Common.Errors.DomainException>()).Which;
        error.Code.Should().Be("firebase_unavailable");
        error.Kind.Should().Be(Knock.Identity.Api.Common.Errors.DomainErrorKind.ServiceUnavailable);
        trust.Purged.Should().BeEmpty();
        store.Erased.Should().BeEmpty();
        eliminations.Records.Should().BeEmpty();
    }

    [Fact]
    public async Task APhoneChange_KeepsThePreviousUidAndAddsTheNewOne_CA_039_E15()
    {
        var rig = new Rig();
        rig.Store.Sessions.Add(new FakeAccountSession("665f1b2c3d4e5f6071829a01", _userId));
        await rig.SeedAsync(_ownUid);
        var phones = new PhoneProtector(PhoneProtectionTestKeys.Keys());
        var service = new PhoneChangeService(
            rig.Store,
            new Spec039Verifier(new FirebaseIdentity("uid-del-numero-nuevo", "+525598765432")),
            phones,
            new Spec039Cancelled(),
            new Spec039Outbox(),
            new Spec039Clock(DateTimeOffset.UtcNow),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PhoneChangeService>.Instance,
            rig.Registry);

        (await service.ConfirmAsync(_sub, "665f1b2c3d4e5f6071829a01", "synthetic-token", CancellationToken.None)).Should().BeTrue();

        (await rig.StoredUidsAsync()).Should().Equal(_ownUid, "uid-del-numero-nuevo");
    }

    [Fact]
    public async Task NoLogEntryCarriesAFirebaseUid_CA_039_E16()
    {
        var rig = new Rig();
        await rig.SeedAsync(_ownUid, "uid-2", "uid-3", "uid-4", "uid-5");
        rig.Users.Down = true;

        await rig.Registry.RememberAsync(_userId, _sub, "uid-6", CancellationToken.None);
        await rig.Eraser.EraseAsync(rig.Account, CancellationToken.None);

        rig.Logs.Entries.Concat(rig.EraserLogs.Entries).Select(e => e.Message).Should().NotContain(m => m.Contains("uid-", StringComparison.Ordinal) || m.Contains(_ownUid, StringComparison.Ordinal));
    }
}
