extern alias gateway;

using AwesomeAssertions;
using gateway::Knock.Gateway.Hosting.AppCheck;
using Knock.TestKit;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace Knock.UnitTest.Gateway;

/// <summary>Spec 065: verificación del token de App Check y renovación de llaves, con llaves de prueba y un servidor simulado.</summary>
public sealed class Spec065VerificadorTests : IDisposable
{
    private readonly AppCheckTestKey _key = new();

    public void Dispose() => _key.Dispose();

    [Fact]
    public async Task Token_Firmado_Con_La_Llave_Publicada_Es_Valido_CA_065_03()
    {
        await using var kit = await VerifierKit.StartAsync(new FakeJwksHandler(_key.Jwks));

        (await kit.ClassifyAsync(_key.Issue())).Should().Be("valido");
        kit.Handler.Urls.Should().ContainSingle().Which.Should().Be(new Uri("https://firebaseappcheck.googleapis.com/v1/jwks"));
    }

    [Theory]
    [InlineData("ausente", "ausente")]
    [InlineData("vacio", "invalido")]
    [InlineData("texto", "invalido")]
    [InlineData("grande", "invalido")]
    [InlineData("repetido", "invalido")]
    [InlineData("sin-firma", "invalido")]
    [InlineData("hmac", "invalido")]
    [InlineData("rs384", "invalido")]
    [InlineData("tipo", "invalido")]
    [InlineData("otra-llave", "invalido")]
    [InlineData("emisor", "invalido")]
    [InlineData("audiencia", "invalido")]
    [InlineData("sin-app", "invalido")]
    [InlineData("vencido", "vencido")]
    [InlineData("vencido-otra-llave", "invalido")]
    [InlineData("app", "app_no_permitida")]
    public async Task Cada_Token_Tiene_Un_Resultado_CA_065_02(string caso, string esperado)
    {
        using var other = new AppCheckTestKey(_key.Kid);
        await using var kit = await VerifierKit.StartAsync(new FakeJwksHandler(_key.Jwks));
        StringValues header = caso switch
        {
            "ausente" => StringValues.Empty,
            "vacio" => new StringValues(string.Empty),
            "texto" => "esto no es un token",
            "grande" => _key.Issue(subject: new string('a', 5000)),
            "repetido" => new StringValues([_key.Issue(), _key.Issue()]),
            "sin-firma" => _key.IssueUnsigned(),
            "hmac" => _key.IssueHmac(),
            "rs384" => _key.Issue(algorithm: "RS384"),
            "tipo" => _key.Issue(type: "at+jwt"),
            "otra-llave" => other.Issue(),
            "emisor" => _key.Issue(issuer: "https://firebaseappcheck.googleapis.com/999999999999"),
            "audiencia" => _key.Issue(audience: "projects/999999999999"),
            "sin-app" => _key.Issue(subject: null),
            "vencido" => _key.Issue(expires: DateTime.UtcNow.AddMinutes(-1)),
            "vencido-otra-llave" => other.Issue(expires: DateTime.UtcNow.AddMinutes(-1)),
            _ => _key.Issue(subject: "1:000000000001:android:bbbbbbbbbbbbbbbb"),
        };

        (await kit.Verifier.ClassifyAsync(header)).Should().Be(esperado);
    }

    [Fact]
    public async Task Lote_De_Kid_Desconocidos_Pide_Una_Sola_Renovacion_En_5_Minutos_CA_065_05()
    {
        await using var kit = await VerifierKit.StartAsync(new FakeJwksHandler(_key.Jwks));
        kit.Handler.Requests.Should().Be(1);

        for (var i = 0; i < 50; i++)
        {
            (await kit.ClassifyAsync(_key.Issue(kid: "desconocido-" + i))).Should().Be("invalido");
        }

        await kit.WaitForRequestsAsync(2);
        kit.Clock.Advance(TimeSpan.FromMinutes(4));
        await kit.ClassifyAsync(_key.Issue(kid: "otro"));
        await Task.Delay(200);
        kit.Handler.Requests.Should().Be(2);

        kit.Clock.Advance(TimeSpan.FromMinutes(1));
        await kit.ClassifyAsync(_key.Issue(kid: "otro-mas"));
        await kit.WaitForRequestsAsync(3);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("no es json")]
    [InlineData("""{"keys":[{"kty":"oct","kid":"llave-de-prueba","k":"AAAA"}]}""")]
    public async Task Sin_Llaves_Utilizables_Es_Sin_Verificador_CA_065_04(string jwks)
    {
        await using var kit = await VerifierKit.StartAsync(new FakeJwksHandler(jwks));

        (await kit.ClassifyAsync(_key.Issue())).Should().Be("sin_verificador");
    }

    /// <summary>Reloj que solo avanza cuando la prueba lo pide (los temporizadores siguen siendo reales).</summary>
    private sealed class AdjustableClock : TimeProvider
    {
        private TimeSpan _offset = TimeSpan.Zero;

        public void Advance(TimeSpan time) => _offset += time;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _offset;
    }

    /// <summary>El servicio de llaves y el verificador sobre el servidor simulado.</summary>
    private sealed class VerifierKit : IAsyncDisposable
    {
        private readonly AppCheckKeys _keys;

        private VerifierKit(FakeJwksHandler handler)
        {
            Handler = handler;
            _keys = new AppCheckKeys(new HandlerClientFactory(handler), Clock);
            Verifier = new AppCheckVerifier(new AppCheckSettings(AppCheckTestKey.ProjectNumber, [AppCheckTestKey.AppId], Enforce: false), _keys, Clock);
        }

        public FakeJwksHandler Handler { get; }

        public AdjustableClock Clock { get; } = new();

        public AppCheckVerifier Verifier { get; }

        public static async Task<VerifierKit> StartAsync(FakeJwksHandler handler)
        {
            var kit = new VerifierKit(handler);
            await kit._keys.StartAsync(CancellationToken.None);
            await kit._keys.FirstAttempt.WaitAsync(TimeSpan.FromSeconds(10));
            return kit;
        }

        public Task<string> ClassifyAsync(string token) => Verifier.ClassifyAsync(new StringValues(token));

        public async Task WaitForRequestsAsync(int requests)
        {
            for (var i = 0; i < 200 && Handler.Requests < requests; i++)
            {
                await Task.Delay(20);
            }

            Handler.Requests.Should().Be(requests);
        }

        public async ValueTask DisposeAsync()
        {
            await _keys.StopAsync(CancellationToken.None);
            _keys.Dispose();
            Handler.Dispose();
        }

        private sealed class HandlerClientFactory(HttpMessageHandler handler) : IHttpClientFactory
        {
            public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(5) };
        }
    }
}
