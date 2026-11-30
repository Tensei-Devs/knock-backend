extern alias messaging;
using System.Security.Claims;
using AwesomeAssertions;
using Knock.Contracts.Moderation;
using messaging::Knock.Messaging.Api.Modules.Conversaciones;
using messaging::Knock.Messaging.Api.Modules.Conversaciones.Domain;
using messaging::Knock.Messaging.Api.Modules.Moderation;
using messaging::Knock.Messaging.Api.Modules.Moderation.Data;
using messaging::Knock.Messaging.Api.Modules.Moderation.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using NetArchTest.Rules;
using Xunit;

namespace Knock.UnitTest.Conversaciones;

/// <summary>Spec 031 en Mensajería (R-02): el chat usa el moderador de Content Safety con la bandera <c>Moderacion:Habilitado</c> y falla cerrado. Solo datos ficticios y sin red.</summary>
public sealed class Spec031ModeradorMensajeriaTests
{
    [Fact]
    public async Task Habilitado_Rechaza_Por_Umbral_Y_Cuenta_Como_Mensajeria_CA_031_01()
    {
        var chat = new Chat();
        chat.Client.Severity = 4;

        var result = await chat.ReviewAsync("texto de prueba");

        result.Outcome.Should().Be(ModerationOutcome.Rejected);
        chat.Usage.Saved.Should().ContainSingle().Which.Should().Match<ModerationUsage>(u => u.Service == "messaging" && u.Context == ModerationContext.MensajeChat);
        chat.Consumption.Service.Should().Be("messaging");
    }

    [Fact]
    public async Task Habilitado_Aprueba_Un_Texto_Limpio_CA_031_03()
    {
        var chat = new Chat();

        (await chat.ReviewAsync("a las cinco está bien")).Outcome.Should().Be(ModerationOutcome.Allowed);
        chat.Client.Calls.Should().Be(1);
    }

    [Fact]
    public async Task No_Envia_Datos_Personales_A_Azure_CA_031_04()
    {
        var chat = new Chat();

        await chat.ReviewAsync("escríbeme a persona@example.com");

        chat.Client.LastText.Should().NotBeNull().And.NotContain("persona@example.com");
    }

    [Fact]
    public async Task Sin_Respuesta_De_Azure_Falla_Cerrado_Con_Reintento_CA_031_05()
    {
        var chat = new Chat();
        chat.Client.Severity = null;

        var result = await chat.ReviewAsync("texto de prueba");

        result.Outcome.Should().Be(ModerationOutcome.Unavailable);
        result.RetryAfterSeconds.Should().Be(30);
    }

    [Fact]
    public async Task Tope_Diario_De_La_Persona_CA_031_07()
    {
        var chat = new Chat();
        chat.Consumption.Result = QuotaResult.PersonExhausted;

        var result = await chat.ReviewAsync("texto de prueba");

        result.Outcome.Should().Be(ModerationOutcome.LimitReached);
        result.RetryAfterSeconds.Should().BePositive();
        chat.Client.Calls.Should().Be(0);
    }

    [Theory]
    [InlineData(ModerationOutcome.Rejected, DomainErrorKind.Unprocessable, "content_rejected")]
    [InlineData(ModerationOutcome.LimitReached, DomainErrorKind.TooManyRequests, "moderation_limit")]
    [InlineData(ModerationOutcome.Unavailable, DomainErrorKind.ServiceUnavailable, "moderation_unavailable")]
    public void El_Envio_Traduce_La_Decision_CA_031_07(ModerationOutcome outcome, DomainErrorKind kind, string code)
    {
        var error = RechazoDeModeracion.De(new ModerationResult(outcome, null, 30));

        error.Should().NotBeNull();
        error.Kind.Should().Be(kind);
        error.Code.Should().Be(code);
        RechazoDeModeracion.De(new ModerationResult(ModerationOutcome.Allowed)).Should().BeNull();
    }

    [Fact]
    public async Task Sin_Sesion_No_Llama_A_Azure_Y_Falla_Cerrado_CA_031_05()
    {
        var chat = new Chat(sub: null);

        (await chat.ReviewAsync("texto de prueba")).Outcome.Should().Be(ModerationOutcome.Unavailable);
        chat.Client.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Habilitado_Gana_Al_Modo_Sin_Revision_De_Desarrollo_CA_031_01()
    {
        var chat = new Chat(allowWithoutReview: true);
        chat.Client.Severity = 6;

        (await chat.ReviewAsync("texto de prueba")).Outcome.Should().Be(ModerationOutcome.Rejected);
    }

    [Theory]
    [InlineData(false, ModerationOutcome.Unavailable)]
    [InlineData(true, ModerationOutcome.Allowed)]
    public async Task Apagado_Se_Comporta_Como_Antes_CA_031_05(bool allowWithoutReview, ModerationOutcome expected)
    {
        var chat = new Chat(enabled: false, allowWithoutReview: allowWithoutReview);

        (await chat.ReviewAsync("texto de prueba")).Outcome.Should().Be(expected);
        chat.Client.Calls.Should().Be(0);
    }

    [Fact]
    public void Un_Solo_Punto_De_Acceso_En_Mensajeria_CA_031_17()
    {
        var result = Types.InAssembly(typeof(ModerationModuleExtensions).Assembly)
            .That().ResideInNamespace("Knock.Messaging.Api").And().DoNotResideInNamespace("Knock.Messaging.Api.Modules.Moderation")
            .ShouldNot().HaveDependencyOnAny(
                "Knock.Messaging.Api.Modules.Moderation.Services.ContentSafetyClient", "Knock.Messaging.Api.Modules.Moderation.Services.IContentSafetyClient")
            .GetResult();

        result.FailingTypes.Should().BeNullOrEmpty();
    }

    [Fact]
    public void La_Lista_Local_Viaja_Con_Mensajeria_CA_031_18()
    {
        var load = () => ListaLocal.LoadEmbedded();

        load.Should().NotThrow();
    }

    private sealed class Chat(bool enabled = true, bool allowWithoutReview = false, string? sub = "persona-ficticia")
    {
        public FakeClient Client { get; } = new();

        public Store Consumption { get; } = new();

        public Records Usage { get; } = new();

        public async Task<ModerationResult> ReviewAsync(string text)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Moderacion:Habilitado"] = enabled ? "true" : "false",
                ["Moderacion:ContentSafety:Endpoint"] = "https://cs.example.invalid/",
                ["Moderacion:PermitirSinModeracion"] = allowWithoutReview ? "true" : "false",
            }).Build();
            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = "Development" });
            services.AddLogging();
            services.AddModerationModule(configuration);
            services.AddConversacionesModule();
            services.Replace(ServiceDescriptor.Singleton<IContentSafetyClient>(Client));
            services.Replace(ServiceDescriptor.Singleton<IConsumoModeracionStore>(Consumption));
            services.Replace(ServiceDescriptor.Singleton<IUsoModeracionStore>(Usage));
            await using var provider = services.BuildServiceProvider();
            var context = new DefaultHttpContext();
            if (sub is not null)
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", sub)], "pruebas"));
            }

            if (provider.GetService<IHttpContextAccessor>() is { } accessor)
            {
                accessor.HttpContext = context;
            }

            return await provider.GetRequiredService<IContentModerator>().ReviewTextAsync(text, CancellationToken.None);
        }
    }

    private sealed class FakeClient : IContentSafetyClient
    {
        /// <summary>Severidad de odio que responde Azure; nulo = no respondió.</summary>
        public int? Severity { get; set; } = 0;

        public int Calls { get; private set; }

        public string? LastText { get; private set; }

        public Task<SafetyAnalysis?> AnalyzeTextAsync(string text, CancellationToken cancellationToken)
        {
            Calls++;
            LastText = text;
            return Task.FromResult(Severity is { } severity ? new SafetyAnalysis(new Dictionary<string, int> { ["Hate"] = severity }) : null);
        }

        public Task<SafetyAnalysis?> AnalyzeImageAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken) => Task.FromResult<SafetyAnalysis?>(null);
    }

    private sealed class Store : IConsumoModeracionStore
    {
        public QuotaResult Result { get; set; } = QuotaResult.Reserved;

        public string? Service { get; private set; }

        public Task<(CacheLookup Lookup, CachedDecision? Decision)> GetCachedAsync(string kind, string fingerprint, CancellationToken cancellationToken) =>
            Task.FromResult<(CacheLookup, CachedDecision?)>((CacheLookup.Miss, null));

        public Task SetCachedAsync(string kind, string fingerprint, CachedDecision decision, TimeSpan lifetime, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<QuotaReservation> ReserveAsync(string service, string user, DateOnly day, int monthlyLimit, int personLimit, CancellationToken cancellationToken)
        {
            Service = service;
            return Task.FromResult(new QuotaReservation(Result, 1));
        }

        public Task<bool> TryMarkAlertAsync(string service, DateOnly day, CancellationToken cancellationToken) => Task.FromResult(false);
    }

    private sealed class Records : IUsoModeracionStore
    {
        public List<ModerationUsage> Saved { get; } = [];

        public Task SaveAsync(ModerationUsage usage, CancellationToken cancellationToken)
        {
            Saved.Add(usage);
            return Task.CompletedTask;
        }
    }
}
