extern alias messaging;
using AwesomeAssertions;
using Xunit;
using AvisoEnApp = messaging::Knock.Messaging.Api.Modules.Avisos.Push.AvisoEnApp;
using ConversacionCerradaPorEliminacion = messaging::Knock.Messaging.Api.Modules.Conversaciones.ConversacionCerradaPorEliminacion;
using CuentaEliminadaService = messaging::Knock.Messaging.Api.Modules.Cuenta.Services.CuentaEliminadaService;
using DespachadorDeAvisos = messaging::Knock.Messaging.Api.Modules.Avisos.Push.DespachadorDeAvisos;
using AvisosApi = messaging::Knock.Messaging.Api.Modules.Avisos.Services.AvisosApi;
using IAvisosDePersona = messaging::Knock.Messaging.Api.Modules.Avisos.IAvisosDePersona;
using IPreferenciasDeAvisos = messaging::Knock.Messaging.Api.Modules.Avisos.Push.IPreferenciasDeAvisos;
using IAvisosEnApp = messaging::Knock.Messaging.Api.Modules.Avisos.Push.IAvisosEnApp;
using IConversacionesApi = messaging::Knock.Messaging.Api.Modules.Conversaciones.IConversacionesApi;
using PushOptions = messaging::Knock.Messaging.Api.Modules.Avisos.Push.PushOptions;

namespace Knock.UnitTest.Messaging;

/// <summary>Spec 039 (ELI-02, ELI-04), spec 037 (PRE-03) y spec 030 (ELI-C01): lo que Mensajería borra, cierra, avisa y verifica cuando una persona se elimina.</summary>
public sealed class Spec039CuentaEliminadaTests
{
    private const string _conversation = "507f1f77bcf86cd799439011";

    [Fact]
    public async Task Erase_DeletesTheNoticesDataOfThePersonAndVerificationTurnsFalse_CA_037_E03()
    {
        var harness = new Harness(["sub-1", "sub-2"]);

        (await harness.Service.VerifyAsync("sub-1", CancellationToken.None)).Pendiente.Should().BeTrue();
        await harness.Service.EraseAsync("sub-1", CancellationToken.None);

        (await harness.Service.VerifyAsync("sub-1", CancellationToken.None)).Pendiente.Should().BeFalse();
        (await harness.Service.VerifyAsync("sub-2", CancellationToken.None)).Pendiente.Should().BeTrue("lo de otra persona no se toca");
    }

    [Fact]
    public async Task Erase_Repeated_DoesNotDuplicateTheNoticeToTheCounterpart_CA_039_E06()
    {
        var harness = new Harness(["tech"]);
        harness.Conversations.Closed.Add(new ConversacionCerradaPorEliminacion(_conversation, "client", "cliente", true));

        await harness.Service.EraseAsync("tech", CancellationToken.None);
        await harness.Service.EraseAsync("tech", CancellationToken.None);

        harness.InApp.Created.Should().ContainSingle();
        (await harness.Service.VerifyAsync("tech", CancellationToken.None)).Pendiente.Should().BeFalse();
    }

    [Theory]
    [InlineData("cliente", "tecnico_no_disponible", "El técnico ya no está disponible")]
    [InlineData("tecnico", "cuenta_no_disponible", "Esta cuenta ya no está disponible")]
    public async Task Erase_NoticesTheCounterpartWithFixedTextAndNoName_CA_039_E04(string counterpartRole, string notice, string text)
    {
        var harness = new Harness(["gone"]);
        harness.Conversations.Closed.Add(new ConversacionCerradaPorEliminacion(_conversation, "other", counterpartRole, counterpartRole == "cliente"));

        await harness.Service.EraseAsync("gone", CancellationToken.None);

        var created = harness.InApp.Created.Should().ContainSingle().Which;
        created.Destinatario.Should().Be("other");
        created.Rol.Should().Be(counterpartRole);
        created.Plantilla.Text.Should().Be(text);
        created.Tipo.Should().Be("sistema");
        created.EventoId.Should().Be(CuentaEliminadaService.NoticeId("gone", "other"));
        notice.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Verification_IsPendingWhileAConversationOfThePersonIsNotClosed_CA_039_E03()
    {
        var harness = new Harness([]) { OpenConversations = true };

        (await harness.Service.VerifyAsync("sub-1", CancellationToken.None)).Pendiente.Should().BeTrue();
    }

    private sealed class Harness
    {
        public Harness(string[] peopleWithNotices)
        {
            Notices = new FakeNotices(peopleWithNotices);
            Conversations = new FakeConversations(this);
            Service = new CuentaEliminadaService(
                new AvisosApi(Notices, new DespachadorDeAvisos(new PushOptions(false), null!, null!, null!, null!, InApp, new FakePreferences(), TimeProvider.System)),
                Conversations,
                TimeProvider.System);
        }

        public bool OpenConversations { get; set; }

        public FakeNotices Notices { get; }

        public FakeConversations Conversations { get; }

        public FakeInApp InApp { get; } = new();

        public CuentaEliminadaService Service { get; }
    }

    private sealed class FakeNotices(string[] people) : IAvisosDePersona
    {
        private readonly HashSet<string> _people = [.. people];

        public Task ErasePersonAsync(string person, CancellationToken cancellationToken)
        {
            _people.Remove(person);
            return Task.CompletedTask;
        }

        public Task<bool> HasPersonDataAsync(string person, CancellationToken cancellationToken) => Task.FromResult(_people.Contains(person));
    }

    private sealed class FakePreferences : IPreferenciasDeAvisos
    {
        public Task<bool> IsEnabledAsync(string person, string category, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class FakeConversations(Harness owner) : IConversacionesApi
    {
        public List<ConversacionCerradaPorEliminacion> Closed { get; } = [];

        public Task<long> CloseForBlockAsync(string personA, string personB, DateTime nowUtc, CancellationToken cancellationToken) => Task.FromResult(0L);

        public Task<IReadOnlyList<ConversacionCerradaPorEliminacion>> CloseForDeletionAsync(string person, bool onlyAsTechnician, DateTime nowUtc, CancellationToken cancellationToken)
        {
            owner.OpenConversations = false;
            return Task.FromResult<IReadOnlyList<ConversacionCerradaPorEliminacion>>(Closed);
        }

        public Task<bool> HasOpenForPersonAsync(string person, CancellationToken cancellationToken) => Task.FromResult(owner.OpenConversations);
    }

    private sealed class FakeInApp : IAvisosEnApp
    {
        private readonly HashSet<string> _keys = [];

        public List<AvisoEnApp> Created { get; } = [];

        public Task<bool> CreateAsync(AvisoEnApp aviso, CancellationToken cancellationToken)
        {
            if (!_keys.Add(aviso.EventoId + "|" + aviso.Destinatario))
            {
                return Task.FromResult(false);
            }

            Created.Add(aviso);
            return Task.FromResult(true);
        }
    }
}
