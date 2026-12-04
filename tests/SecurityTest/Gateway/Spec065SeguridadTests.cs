extern alias GatewayApi;

using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Security.Cryptography;
using AwesomeAssertions;
using GatewayApi::Knock.Gateway.Hosting;
using GatewayApi::Knock.Gateway.Hosting.AppCheck;
using Knock.Hosting.RateLimiting;
using Knock.IntegrationTest.Support;
using Knock.TestKit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Knock.SecurityTest.Gateway;

/// <summary>Spec 065: seguridad negativa de la observación de App Check en la puerta de entrada real. Solo datos ficticios.</summary>
public sealed class Spec065SeguridadTests : IDisposable
{
    private const string _header = "X-Firebase-AppCheck";
    private static readonly (object?, object?)[] _expectedCounts = [("valido", 3L), ("ausente", 1L)];
    private readonly AppCheckTestKey _key = new();

    public void Dispose() => _key.Dispose();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Servidor_De_Llaves_Caido_O_Lento_No_Frena_Ni_Cambia_La_Respuesta_CA_065_04(bool hangs)
    {
        using var jwks = Jwks(down: !hangs, hangs: hangs);
        await using var host = await Host.StartAsync(jwks, Observe());
        using var metrics = new AppCheckMetrics(host.Services.GetRequiredService<IMeterFactory>());

        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++)
        {
            using var response = await host.SendAsync("/api/v1/oficios/", _key.Issue());
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(4), "ninguna petición espera la descarga (tiempo límite de 5 s)");
        metrics.Results.Should().HaveCount(10).And.OnlyContain(r => r == "sin_verificador");
        jwks.Requests.Should().BeLessThanOrEqualTo(1);
    }

    [Fact]
    public async Task Falla_Dentro_De_La_Comprobacion_No_Llega_A_La_Peticion_CA_065_04()
    {
        using var keys1 = Jwks();
        await using var host = await Host.StartAsync(
            keys1, Observe(), services => services.AddSingleton<TimeProvider>(new BrokenClock()));
        using var metrics = new AppCheckMetrics(host.Services.GetRequiredService<IMeterFactory>());
        await host.WaitForKeysAsync();

        using var response = await host.SendAsync("/api/v1/oficios/", _key.Issue());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        metrics.Results.Should().Equal("sin_verificador");
    }

    [Theory]
    [InlineData("observe")]
    [InlineData("off")]
    public async Task El_Encabezado_No_Se_Reenvia_Ni_Aparece_En_Registros_Trazas_O_Metricas_CA_065_06(string mode)
    {
        var token = _key.Issue();
        var signature = token.Split('.')[^1];
        var traces = new List<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                lock (traces)
                {
                    traces.Add(string.Join(' ', activity.TagObjects.Select(t => t.Key + "=" + t.Value)));
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        var tags = new List<string>();

        var output = await ConsoleCapture.RunAsync(async () =>
        {
            var settings = mode == "off" ? [] : Observe();
            settings["Serilog:MinimumLevel:Default"] = "Verbose";
            settings["Serilog:MinimumLevel:Override:Microsoft.AspNetCore"] = "Verbose";
            using var keys2 = Jwks();
            await using var host = await Host.StartAsync(keys2, settings);
            using var metrics = new AppCheckMetrics(host.Services.GetRequiredService<IMeterFactory>());
            using var response = await host.SendAsync("/api/v1/oficios/", token);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            tags.AddRange(metrics.Measurements.SelectMany(m => m.Tags.Values).Select(v => v?.ToString() ?? string.Empty));
            host.HeadersSeen.Should().NotBeEmpty().And.NotContainKey(_header);
        });

        output.Should().NotBeNullOrWhiteSpace().And.NotContain(signature).And.NotContain(AppCheckTestKey.AppId);
        string.Join('\n', traces).Should().NotContain(signature).And.NotContain(AppCheckTestKey.AppId);
        string.Join('\n', tags).Should().NotContain(signature).And.NotContain(AppCheckTestKey.AppId);
    }

    [Theory]
    [InlineData("exigir", AppCheckTestKey.ProjectNumber, AppCheckTestKey.AppId)]
    [InlineData("enforce", null, AppCheckTestKey.AppId)]
    [InlineData("Observe-secreto", AppCheckTestKey.ProjectNumber, AppCheckTestKey.AppId)]
    [InlineData("", AppCheckTestKey.ProjectNumber, AppCheckTestKey.AppId)]
    [InlineData("observe", null, AppCheckTestKey.AppId)]
    [InlineData("observe", "proyecto-secreto", AppCheckTestKey.AppId)]
    [InlineData("observe", AppCheckTestKey.ProjectNumber, null)]
    [InlineData("observe", AppCheckTestKey.ProjectNumber, " ")]
    public async Task Configuracion_Mala_Impide_Arrancar_Sin_Imprimir_Valores_CA_065_08(string mode, string? project, string? app)
    {
        var settings = new Dictionary<string, string?> { ["AppCheck:Modo"] = mode };
        if (project is not null)
        {
            settings["AppCheck:NumeroDeProyecto"] = project;
        }

        if (app is not null)
        {
            settings["AppCheck:AppsPermitidas:0"] = app;
        }

        var start = async () =>
        {
            using var keys3 = Jwks();
            await using var host = await Host.StartAsync(keys3, settings);
        };

        var error = (await start.Should().ThrowAsync<InvalidOperationException>()).Which.ToString();
        error.Should().Contain("AppCheck:")
            .And.NotContain("secreto").And.NotContain(AppCheckTestKey.ProjectNumber).And.NotContain(AppCheckTestKey.AppId);
    }

    [Fact]
    public async Task Token_Valido_No_Sustituye_La_Sesion_CA_065_09()
    {
        using var keys4 = Jwks();
        await using var host = await Host.StartAsync(keys4, Observe());
        using var metrics = new AppCheckMetrics(host.Services.GetRequiredService<IMeterFactory>());
        await host.WaitForKeysAsync();

        using var response = await host.SendAsync("/api/v1/me/perfil", _key.Issue());

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        metrics.Results.Should().Equal("valido");
        host.HeadersSeen.Should().BeEmpty();
    }

    [Fact]
    public async Task Solo_Existen_El_Contador_Y_El_Registro_Con_Sus_Campos_CA_065_11()
    {
        var logs = new CapturingLogger();
        var clock = new MinuteClock();
        using var keys5 = Jwks();
        await using var host = await Host.StartAsync(
            keys5,
            Observe(),
            services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                services.AddSingleton<ILogger<AppCheckRecorder>>(logs);
            });
        using var metrics = new AppCheckMetrics(host.Services.GetRequiredService<IMeterFactory>());
        await host.WaitForKeysAsync();
        var recorder = host.Services.GetRequiredService<AppCheckRecorder>();

        foreach (var token in new[] { _key.Issue(), _key.Issue(), _key.Issue(), null })
        {
            using var response = await host.SendAsync("/api/v1/oficios/?q=secreto", token);
        }

        recorder.Flush();
        logs.Entries.Should().BeEmpty("el minuto sigue abierto");
        clock.Now = clock.Now.AddMinutes(1);
        recorder.Flush();
        recorder.Flush();

        metrics.Measurements.Should().HaveCount(4).And.OnlyContain(m => m.Tags.Count == 2);
        metrics.Measurements.SelectMany(m => m.Tags.Keys).Distinct().Should().BeEquivalentTo("resultado", "ruta");
        logs.Entries.Should().HaveCount(2);
        foreach (var (name, fields) in logs.Entries)
        {
            name.Should().Be("appcheck_observacion");
            fields.Keys.Should().BeEquivalentTo("resultado", "ruta", "cantidad", "minuto");
            fields["ruta"].Should().Be("/api/v1/oficios/{**resto}");
            fields["minuto"].Should().Be("2026-11-29T12:00Z");
        }

        logs.Entries.Select(e => (e.Fields["resultado"], e.Fields["cantidad"])).Should()
            .BeEquivalentTo(_expectedCounts);
    }

    [Fact]
    public async Task En_Enforce_Solo_Pasa_El_Token_Valido_CA_065_12()
    {
        using var keys = Jwks();
        await using var host = await Host.StartAsync(keys, Enforce());
        await host.WaitForKeysAsync();

        using var missing = await host.SendAsync("/api/v1/oficios/", token: null);
        using var garbage = await host.SendAsync("/api/v1/oficios/", "no-es-un-token");
        // Tres segmentos que no son un JWT: no puede caer en «sin_verificador» y pasar.
        using var shaped = await host.SendAsync("/api/v1/oficios/", "a.b.c");

        foreach (var rejected in new[] { missing, garbage, shaped })
        {
            rejected.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await rejected.Content.ReadAsStringAsync()).Should().Contain("app_check_required").And.NotContain("no-es-un-token");
        }

        host.HeadersSeen.Should().BeEmpty("lo rechazado no llega al servicio");
        using var valid = await host.SendAsync("/api/v1/oficios/", _key.Issue());
        valid.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/api/v1/me/perfil")]
    [InlineData("/api/v1/panel/usuarios")]
    [InlineData("/hubs/chat?access_token=a.b.c")]
    public async Task Un_Token_De_Sesion_Mal_Formado_Responde_401_No_500_CA_009_JWT(string path)
    {
        using var keys = Jwks();
        await using var host = await Host.StartAsync(keys, []);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer a.b.c");

        using var response = await host.Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        host.HeadersSeen.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/hubs/chat", "text/event-stream")]
    [InlineData("/api/v1/me/perfil", "text/plain")]
    public async Task Un_Rechazo_Sin_Formato_Aceptado_Responde_401_No_500_CA_009_JWT(string path, string accept)
    {
        using var keys = Jwks();
        await using var host = await Host.StartAsync(keys, []);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.TryAddWithoutValidation("Accept", accept);

        using var response = await host.Client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Be("Bearer");
        host.HeadersSeen.Should().BeEmpty();
    }

    [Fact]
    public async Task En_Enforce_Sin_Llaves_No_Se_Bloquea_A_Nadie_CA_065_13()
    {
        using var keys = Jwks(down: true);
        await using var host = await Host.StartAsync(keys, Enforce());

        using var response = await host.SendAsync("/api/v1/oficios/", _key.Issue());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static Dictionary<string, string?> Enforce()
    {
        var settings = Observe();
        settings["AppCheck:Modo"] = "enforce";
        return settings;
    }

    private FakeJwksHandler Jwks(bool down = false, bool hangs = false) => new(_key.Jwks) { Down = down, Hangs = hangs };

    private static Dictionary<string, string?> Observe() => new()
    {
        ["AppCheck:Modo"] = "observe",
        ["AppCheck:NumeroDeProyecto"] = AppCheckTestKey.ProjectNumber,
        ["AppCheck:AppsPermitidas:0"] = AppCheckTestKey.AppId,
    };

    /// <summary>Un reloj roto: cualquier lectura de la hora lanza, para probar que la falla no llega a la petición.</summary>
    private sealed class BrokenClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => throw new InvalidOperationException("spec065 simulated failure");
    }

    private sealed class MinuteClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 29, 12, 0, 20, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CapturingLogger : ILogger<AppCheckRecorder>
    {
        public List<(string Name, Dictionary<string, object?> Fields)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((
                eventId.Name ?? string.Empty,
                ((IEnumerable<KeyValuePair<string, object?>>)state!).Where(p => p.Key != "{OriginalFormat}").ToDictionary(p => p.Key, p => p.Value)));
    }

    private sealed class NotRevoked : IRevokedSessions
    {
        public Task<bool> IsRevokedAsync(string sessionId, CancellationToken cancellationToken) => Task.FromResult(false);
    }

    private sealed class Unlimited : IRequestCounter
    {
        public Task<(long Count, TimeSpan Remaining)> HitAsync(string key, TimeSpan window, CancellationToken cancellationToken) =>
            Task.FromResult((1L, window));
    }

    /// <summary>La puerta de entrada real delante de un servicio de mentira que anota los encabezados que recibe.</summary>
    private sealed class Host : IAsyncDisposable
    {
        private WebApplication _service = null!;
        private WebApplicationFactory<GatewayApi::Program> _base = null!;
        private WebApplicationFactory<GatewayApi::Program> _factory = null!;
        private static readonly string[] _clusters = ["identidad", "mercado", "mensajeria"];
        private HttpClient? _client;

        public Dictionary<string, string> HeadersSeen { get; private set; } = [];

        public IServiceProvider Services => _factory.Services;

        public HttpClient Client => _client!;

        public static async Task<Host> StartAsync(
            FakeJwksHandler jwks, Dictionary<string, string?> settings, Action<IServiceCollection>? configure = null)
        {
            var host = new Host();
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            host._service = builder.Build();
            host._service.Map("/{**ruta}", (HttpContext context) =>
            {
                host.HeadersSeen = context.Request.Headers.ToDictionary(p => p.Key, p => p.Value.ToString(), StringComparer.OrdinalIgnoreCase);
                return Results.Ok();
            });
            await host._service.StartAsync();
            var address = host._service.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/";

            host._base = new WebApplicationFactory<GatewayApi::Program>();
            host._factory = host._base.WithWebHostBuilder(web =>
            {
                web.UseSetting("Jwt:SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
                web.UseSetting("ConnectionStrings:KnockRedis", "127.0.0.1:6390,password=Kn0ck" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)));
                foreach (var cluster in _clusters)
                {
                    web.UseSetting($"ReverseProxy:Clusters:{cluster}:Destinations:principal:Address", address);
                }

                foreach (var (key, value) in settings)
                {
                    web.UseSetting(key, value);
                }

                web.ConfigureServices(services =>
                {
                    services.AddSingleton<IRevokedSessions>(new NotRevoked());
                    services.AddSingleton<IRequestCounter>(new Unlimited());
                    services.AddHttpClient("appcheck-jwks").ConfigurePrimaryHttpMessageHandler(() => jwks);
                    configure?.Invoke(services);
                });
            });
            try
            {
                host._client = host._factory.CreateClient();
            }
            catch
            {
                await host.DisposeAsync();
                throw;
            }

            return host;
        }

        public Task WaitForKeysAsync() => Services.GetRequiredService<AppCheckKeys>().FirstAttempt.WaitAsync(TimeSpan.FromSeconds(10));

        public async Task<HttpResponseMessage> SendAsync(string path, string? token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
            if (token is not null)
            {
                request.Headers.TryAddWithoutValidation(_header, token);
            }

            return await _client!.SendAsync(request);
        }

        public async ValueTask DisposeAsync()
        {
            _client?.Dispose();
            await _factory.DisposeAsync();
            await _base.DisposeAsync();
            await _service.DisposeAsync();
        }
    }
}
