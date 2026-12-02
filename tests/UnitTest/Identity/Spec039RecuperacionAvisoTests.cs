using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>Spec 039, enmienda del 2026-12-01 (SEL-03 a y b, CA-E03 y CA-E04b): al crearse un caso la cuenta recibe el aviso de seguridad y el caso guarda si hubo actividad reciente. Sin MongoDB.</summary>
public class Spec039RecuperacionAvisoTests
{
    private const string _oldPhone = "+525512345678";
    private const string _newPhone = "+525598765432";
    private const string _userId = "665f1b2c3d4e5f6071829304";
    private const string _sub = "f0000000-0000-8000-8000-000000000001";
    private static readonly DateTimeOffset _now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed record Rig(AccessRecoveryService Service, FakeAccountStore Store, Spec039Outbox Outbox);

    private static Rig Build(params (TimeSpan Ago, bool Revoked, bool Expired)[] sessions)
    {
        var phones = new PhoneProtector(PhoneProtectionTestKeys.Keys());
        var store = new FakeAccountStore();
        store.Accounts.Add(new AccountSnapshot(_userId, _sub, AccountState.Active, true, phones.Hash(_oldPhone).Value, null));
        foreach (var (ago, revoked, expired) in sessions)
        {
            store.Sessions.Add(new FakeAccountSession(Guid.NewGuid().ToString("N"), _userId) { LastActivity = _now.UtcDateTime - ago, Revoked = revoked, Expired = expired });
        }

        var outbox = new Spec039Outbox();
        var service = new AccessRecoveryService(
            store, outbox, new Spec039Verifier(new FirebaseIdentity("uid-nuevo-0001", _newPhone)), phones, new AlwaysAllowLimiter(), new Spec039Clock(_now), NullLogger<AccessRecoveryService>.Instance);
        return new Rig(service, store, outbox);
    }

    private sealed class AlwaysAllowLimiter : IRecoveryAttemptLimiter
    {
        public bool TryAcquire(string key, out TimeSpan retryAfter)
        {
            retryAfter = TimeSpan.Zero;
            return true;
        }
    }

    private static AccessRecoveryInput Input() => new("synthetic-token", _oldPhone, "tecnico");

    [Fact]
    public async Task A_Case_Of_An_Account_With_A_Recent_Session_Notifies_The_Holder_And_Records_Recent_Activity_CA_039_E03()
    {
        var rig = Build((TimeSpan.FromDays(2), false, false));

        await rig.Service.RequestAsync(Input(), CancellationToken.None);

        rig.Store.RecoveryCases.Should().ContainSingle().Which.RecentActivity.Should().BeTrue();
        var notice = rig.Outbox.RecoveryNotices.Should().ContainSingle().Subject;
        notice.Sub.Should().Be(_sub, "el aviso va a la cuenta, por su sub");
        notice.RecoveryId.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task A_Only_Session_With_Activity_Eight_Days_Ago_Is_Not_Recent_Activity_CA_039_E04b()
    {
        var rig = Build((TimeSpan.FromDays(8), false, false));

        await rig.Service.RequestAsync(Input(), CancellationToken.None);

        rig.Store.RecoveryCases.Should().ContainSingle().Which.RecentActivity.Should().BeFalse();
        rig.Outbox.RecoveryNotices.Should().ContainSingle("el aviso se envía siempre que se crea el caso");
    }

    [Fact]
    public async Task Revoked_Or_Expired_Sessions_Do_Not_Count_As_Recent_Activity_CA_039_E04b()
    {
        var rig = Build((TimeSpan.FromHours(1), true, false), (TimeSpan.FromHours(1), false, true));

        await rig.Service.RequestAsync(Input(), CancellationToken.None);

        rig.Store.RecoveryCases.Should().ContainSingle().Which.RecentActivity.Should().BeFalse();
    }

    [Fact]
    public async Task A_Repeated_Request_Does_Not_Send_A_Second_Notice_CA_039_E03()
    {
        var rig = Build((TimeSpan.FromDays(1), false, false));

        await rig.Service.RequestAsync(Input(), CancellationToken.None);
        await rig.Service.RequestAsync(Input(), CancellationToken.None);

        rig.Outbox.RecoveryNotices.Should().ContainSingle("el segundo intento encuentra el caso abierto y no crea otro");
    }
}
