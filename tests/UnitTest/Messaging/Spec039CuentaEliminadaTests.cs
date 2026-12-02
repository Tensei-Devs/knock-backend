extern alias messaging;
using AwesomeAssertions;
using Xunit;
using CuentaEliminadaService = messaging::Knock.Messaging.Api.Modules.Cuenta.Services.CuentaEliminadaService;
using IAvisosApi = messaging::Knock.Messaging.Api.Modules.Avisos.IAvisosApi;

namespace Knock.UnitTest.Messaging;

/// <summary>Spec 039 (ELI-02) y spec 037 (PRE-03): lo que Mensajería borra y verifica cuando una persona se elimina.</summary>
public sealed class Spec039CuentaEliminadaTests
{
    [Fact]
    public async Task Erase_DeletesTheNoticesDataOfThePersonAndVerificationTurnsFalse_CA_037_E03()
    {
        var notices = new FakeNotices("sub-1", "sub-2");
        var service = new CuentaEliminadaService(notices);

        (await service.VerifyAsync("sub-1", CancellationToken.None)).Pendiente.Should().BeTrue();
        await service.EraseAsync("sub-1", CancellationToken.None);

        (await service.VerifyAsync("sub-1", CancellationToken.None)).Pendiente.Should().BeFalse();
        (await service.VerifyAsync("sub-2", CancellationToken.None)).Pendiente.Should().BeTrue("lo de otra persona no se toca");
    }

    [Fact]
    public async Task Erase_Repeated_DoesNothingTheSecondTime_CA_039_E06()
    {
        var notices = new FakeNotices("sub-1");
        var service = new CuentaEliminadaService(notices);

        await service.EraseAsync("sub-1", CancellationToken.None);
        await service.EraseAsync("sub-1", CancellationToken.None);

        (await service.VerifyAsync("sub-1", CancellationToken.None)).Pendiente.Should().BeFalse();
    }

    private sealed class FakeNotices(params string[] people) : IAvisosApi
    {
        private readonly HashSet<string> _people = [.. people];

        public Task ErasePersonAsync(string person, CancellationToken cancellationToken)
        {
            _people.Remove(person);
            return Task.CompletedTask;
        }

        public Task<bool> HasPersonDataAsync(string person, CancellationToken cancellationToken) => Task.FromResult(_people.Contains(person));
    }
}
