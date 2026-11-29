using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using Knock.Gateway.Hosting;
using Knock.Hosting.RateLimiting;
using Knock.IntegrationTest.Support;
using Knock.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Knock.IntegrationTest.Gateway;

/// <summary>Spec 065: la puerta de entrada real en <c>off</c> y en <c>observe</c>, con un servidor de llaves simulado. Solo datos ficticios.</summary>
public sealed class Spec065ObservacionTests : IDisposable
{
    private const string _header = "X-Firebase-AppCheck";
    private readonly AppCheckTestKey _key = new();

    public void Dispose() => _key.Dispose();

    [Fact]
    public async Task Apagado_No_Mide_Ni_Llama_A_Google_Y_Responde_Igual_CA_065_01()
    {
        using var jwks = Jwks();
        using var meters = new CapturingMeterFactory();
        await using var host = await StartAsync(jwks, observe: false, meters);

        foreach (var token in new[] { null, "basura", _key.Issue() })
        {
            using var response = await SendAsync(host, HttpMethod.Get, "/api/v1/colonias/en-punto", token);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        jwks.Requests.Should().Be(0);
        meters.Names.Should().NotContain("Knock.Gateway.AppCheck");
    }

    [Fact]
    public async Task Observando_La_Respuesta_Es_Igual_Que_Apagado_Y_Cada_Peticion_Cuenta_Una_Vez_CA_065_02()
    {
        using var other = new AppCheckTestKey(_key.Kid);
        (string? Token, string Result)[] cases =
        [
            (null, "ausente"),
            ("basura", "invalido"),
            (_key.Issue(expires: DateTime.UtcNow.AddMinutes(-5)), "vencido"),
            (other.Issue(), "invalido"),
            (_key.IssueHmac(), "invalido"),
            (_key.Issue(issuer: "https://firebaseappcheck.googleapis.com/999999999999", audience: "projects/999999999999"), "invalido"),
            (_key.Issue(subject: "1:000000000001:android:bbbbbbbbbbbbbbbb"), "app_no_permitida"),
            (_key.Issue(), "valido"),
        ];
        using var keys1 = Jwks();
        await using var off = await StartAsync(keys1, observe: false);
        using var meters = new CapturingMeterFactory();
        using var keys2 = Jwks();
        await using var on = await StartAsync(keys2, observe: true, meters);
        await WaitForKeysAsync(meters, on);

        foreach (var (token, result) in cases)
        {
            foreach (var path in new[] { "/api/v1/colonias/en-punto", "/api/v1/oficios/" })
            {
                using var expected = await SendAsync(off, HttpMethod.Get, path, token);
                using var actual = await SendAsync(on, HttpMethod.Get, path, token);

                actual.StatusCode.Should().Be(expected.StatusCode);
                (await actual.Content.ReadAsStringAsync()).Should().Be(await expected.Content.ReadAsStringAsync());
                HeaderNames(actual).Should().BeEquivalentTo(HeaderNames(expected));
            }

            meters.Metrics.Results.TakeLast(2).Should().Equal(result, result);
        }

        meters.Metrics.Measurements.Should().HaveCount(cases.Length * 2).And.OnlyContain(m => m.Value == 1);
        meters.Metrics.Measurements.Select(m => (string)m.Tags["ruta"]!).Distinct()
            .Should().BeEquivalentTo("/api/v1/colonias/{**resto}", "/api/v1/oficios/{**resto}");
    }

    [Theory]
    [InlineData("GET", "/health")]
    [InlineData("GET", "/health/ready")]
    [InlineData("GET", "/api/v1/panel/resumen")]
    [InlineData("GET", "/api/v1/admin/lista-espera")]
    [InlineData("POST", "/api/v1/panel/activacion")]
    [InlineData("GET", "/interno/secreto")]
    [InlineData("GET", "/hubs/chat/negotiate")]
    [InlineData("OPTIONS", "/api/v1/colonias/en-punto")]
    public async Task Fuera_De_Alcance_No_Se_Evalua_Ni_Se_Cuenta_CA_065_07(string method, string path)
    {
        using var meters = new CapturingMeterFactory();
        using var keys3 = Jwks();
        await using var host = await StartAsync(keys3, observe: true, meters);
        await WaitForKeysAsync(meters, host);

        using var response = await SendAsync(host, new HttpMethod(method), path, _key.Issue());

        meters.Metrics.Measurements.Should().BeEmpty();
    }

    private FakeJwksHandler Jwks() => new(_key.Jwks);

    private static string[] HeaderNames(HttpResponseMessage response) =>
        [.. response.Headers.Concat(response.Content.Headers).Select(h => h.Key).Order(StringComparer.Ordinal)];

    private static async Task<HttpResponseMessage> SendAsync(GatewayHost host, HttpMethod method, string path, string? token)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GatewayTestSupport.IssueToken());
        if (token is not null)
        {
            request.Headers.TryAddWithoutValidation(_header, token);
        }

        return await host.Client.SendAsync(request);
    }

    /// <summary>Las llaves llegan en segundo plano: espera a que un token bueno cuente como válido y descarta esas mediciones.</summary>
    private async Task WaitForKeysAsync(CapturingMeterFactory meters, GatewayHost host)
    {
        for (var i = 0; i < 200; i++)
        {
            using var response = await SendAsync(host, HttpMethod.Get, "/api/v1/colonias/en-punto", _key.Issue());
            if (meters.Metrics.Results is [.., "valido"])
            {
                meters.Metrics.Measurements.Clear();
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("la comprobación nunca contó un token bueno como valido");
    }

    private static Task<GatewayHost> StartAsync(FakeJwksHandler jwks, bool observe, CapturingMeterFactory? meters = null) =>
        GatewayHost.StartAsync(
            observe
                ? new Dictionary<string, string?>
                {
                    ["AppCheck:Modo"] = "observe",
                    ["AppCheck:NumeroDeProyecto"] = AppCheckTestKey.ProjectNumber,
                    ["AppCheck:AppsPermitidas:0"] = AppCheckTestKey.AppId,
                }
                : null,
            services =>
            {
                services.AddSingleton<IRevokedSessions>(new NoRevokedSessions());
                services.AddSingleton<IRequestCounter>(new NoLimitCounter());
                services.AddHttpClient("appcheck-jwks").ConfigurePrimaryHttpMessageHandler(() => jwks);
                if (meters is not null)
                {
                    services.AddSingleton<IMeterFactory>(meters);
                }
            });

    /// <summary>Fábrica de medidores del host: anota los medidores creados y escucha el contador de la spec.</summary>
    private sealed class CapturingMeterFactory : IMeterFactory
    {
        private readonly List<Meter> _meters = [];

        public CapturingMeterFactory() => Metrics = new AppCheckMetrics(this);

        public AppCheckMetrics Metrics { get; }

        public IReadOnlyList<string> Names
        {
            get
            {
                lock (_meters)
                {
                    return [.. _meters.Select(m => m.Name)];
                }
            }
        }

        public Meter Create(MeterOptions options)
        {
            options.Scope = this;
            var meter = new Meter(options);
            lock (_meters)
            {
                _meters.Add(meter);
            }

            return meter;
        }

        // El host la «libera» al apagarse; las pruebas leen las mediciones después y los medidores no tienen más recursos.
        public void Dispose()
        {
        }
    }
}
