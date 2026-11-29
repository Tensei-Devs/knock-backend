extern alias MarketApi;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Modules.Assistant.Data;
using MarketApi::Knock.Market.Api.Modules.Assistant.Services;
using MarketApi::Knock.Market.Api.Modules.Catalog;
using MarketApi::Knock.Market.Api.Modules.Media;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using StackExchange.Redis;
using Xunit;

namespace Knock.IntegrationTest.Assistant;

public sealed class Spec067SugerenciaTests
{
    private const string _path = "/api/v1/asistente/sugerencia-oficio";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnedPhotoIsRankedOrSkippedWhenDisabled_CA_067_01_CA_067_05_CA_067_07(bool enabled)
    {
        var photo = new PrivatePhoto();
        var classifier = new VisionDouble([new("pipe", 0.92), new("wire", 0.99)]);
        await using var host = await MarketApiFactory.CreateAsync(
            new Dictionary<string, string?>
            {
                ["SugerenciaOficio:Habilitado"] = enabled.ToString(),
                ["SugerenciaOficio:Endpoint"] = "https://knock-test.cognitiveservices.azure.com",
                ["SugerenciaOficio:Umbral"] = "0.5",
            },
            services => ConfigureVision(services, photo, classifier));
        await host.Database.GetCollection<BsonDocument>("oficios").InsertManyAsync(
        [
            Trade("plo", "Plomería", true),
            Trade("ele", "Electricidad", false),
        ]);
        using var client = Authenticate(host, photo.Owner);
        using var response = await client.PostAsJsonAsync(new Uri(_path, UriKind.Relative), new
        {
            archivoId = photo.Id.ToString("N"),
            consentimientoAnalisisFoto = true,
            texto = "Necesito plomería",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var result = await ReadAsync(response);
        Assert.Equal("sugerido", result.GetProperty("estado").GetString());
        var source = result.GetProperty("fuente").GetString();
        var reason = result.TryGetProperty("motivoRespaldo", out var fallback) ? fallback.GetString() : null;
        Assert.True(source == (enabled ? "azure_vision" : "sinonimos"),
            $"Expected enabled={enabled}; source={source}, reason={reason}, reads={photo.Reads}, calls={classifier.Calls}.");
        var suggestion = Assert.Single(result.GetProperty("sugerencias").EnumerateArray());
        Assert.Equal("plo", suggestion.GetProperty("oficioClave").GetString());
        Assert.Equal(enabled, suggestion.TryGetProperty("puntaje", out _));
        Assert.Equal(enabled ? 1 : 0, photo.Reads);
        Assert.Equal(enabled ? 1 : 0, classifier.Calls);
    }

    [Fact]
    public async Task ConsentOwnershipAndValidationPrecedeAnyBlobOrProviderRead_CA_067_03_CA_067_04_CA_067_09()
    {
        var photo = new PrivatePhoto();
        var classifier = new VisionDouble([]);
        await using var host = MarketApiFactory.CreateOffline(services => ConfigureVision(services, photo, classifier));
        using var anonymous = host.CreateClient();
        using var stranger = Authenticate(host, Guid.NewGuid().ToString("D"));
        using var owner = Authenticate(host, photo.Owner);

        using var unauthorized = await PostAsync(anonymous, """{"texto":"Necesito plomería"}""");
        using var missingConsent = await PostAsync(owner, $$"""{"archivoId":"{{photo.Id:N}}"}""");
        using var missing = await PostAsync(stranger, $$"""{"archivoId":"{{Guid.NewGuid():N}}","consentimientoAnalisisFoto":true}""");
        using var forbidden = await PostAsync(stranger, $$"""{"archivoId":"{{photo.Id:N}}","consentimientoAnalisisFoto":true}""");
        using var empty = await PostAsync(owner, "{}");
        using var malformed = await PostAsync(owner, "{");
        using var oversized = await PostAsync(owner, $$"""{"texto":"{{new string('a', 4096)}}"}""");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingConsent.StatusCode);
        Assert.True((await ReadAsync(missingConsent)).GetProperty("errors").TryGetProperty("consentimientoAnalisisFoto", out _));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);
        foreach (var response in new[] { missing, forbidden })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var result = await ReadAsync(response);
            Assert.Equal("photo_not_found", result.GetProperty("code").GetString());
            Assert.DoesNotContain(photo.Id.ToString("N"), result.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(0, photo.Reads);
        Assert.Equal(0, classifier.Calls);
    }

    [Fact]
    public async Task RedisAtomicallyReservesAcrossPeopleAndReplicas_CA_067_08()
    {
        var fixture = await RedisTestFixture.SharedAsync();
        await using var redis = await ConnectionMultiplexer.ConnectAsync(fixture.ConnectionString);
        using var services = new ServiceCollection().AddSingleton<IConnectionMultiplexer>(redis).BuildServiceProvider();
        var options = new VisionOptions
        {
            Limites = new VisionLimits { LlamadasPorMes = 8, LlamadasPorMinuto = 6, LlamadasPorPersonaPorDia = 2 },
        };
        var clock = new VisionFixedClock(new DateTimeOffset(2094, 7, 8, 0, 38, 30, TimeSpan.Zero));
        var first = new VisionQuota(services, options, clock);
        var second = new VisionQuota(services, options, clock);
        var subjects = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid().ToString("D")).ToArray();
        var outcomes = await Task.WhenAll(subjects.SelectMany(subject => Enumerable.Range(0, 8).Select(async i =>
            (Subject: subject, Result: await (i % 2 == 0 ? first : second).ReserveAsync(subject, CancellationToken.None)))));
        var admitted = outcomes.Where(result => result.Result == VisionAdmission.Reserved).ToArray();

        Assert.Equal(6, admitted.Length);
        Assert.All(admitted.GroupBy(result => result.Subject), group => Assert.InRange(group.Count(), 1, 2));
        Assert.DoesNotContain(outcomes, result => result.Result == VisionAdmission.Unavailable);

        clock.Now = clock.Now.AddMinutes(1);
        var nextMinute = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => second.ReserveAsync(Guid.NewGuid().ToString("D"), CancellationToken.None)));
        Assert.Equal(2, nextMinute.Count(result => result == VisionAdmission.Reserved));
        Assert.Equal(3, nextMinute.Count(result => result == VisionAdmission.Limit));
    }

    [Theory]
    [InlineData(0, "unavailable", 2)]
    [InlineData(1, "limit", 0)]
    [InlineData(2, "unavailable", 0)]
    public async Task ProviderOrQuotaFailureFallsBackToTheSameTextRules_CA_067_05(int admission, string reason, int calls)
    {
        var photo = new PrivatePhoto();
        var classifier = new VisionDouble(null, retry: true);
        await using var host = MarketApiFactory.CreateOffline(services =>
        {
            ConfigureVision(services, photo, classifier);
            services.AddSingleton<IOficioTextDetector>(new FixedTextDetector());
            services.AddSingleton<IVisionQuota>(new OpenQuota((VisionAdmission)admission));
        }, new Dictionary<string, string?>
        {
            ["SugerenciaOficio:Habilitado"] = "true",
            ["SugerenciaOficio:Endpoint"] = "https://knock-test.cognitiveservices.azure.com",
            ["SugerenciaOficio:Umbral"] = "0.5",
        });

        using var client = Authenticate(host, photo.Owner);
        using var response = await client.PostAsJsonAsync(new Uri(_path, UriKind.Relative), new
        {
            archivoId = photo.Id.ToString("N"),
            consentimientoAnalisisFoto = true,
            texto = "Necesito plomería",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await ReadAsync(response);
        Assert.Equal("sinonimos", result.GetProperty("fuente").GetString());
        Assert.Equal(reason, result.GetProperty("motivoRespaldo").GetString());
        Assert.Equal(calls, classifier.Calls);
    }

    [Fact]
    public async Task VisionRouteLimitsRequestsAndKeepsInputOutOfLogs_CA_067_09_CA_067_10()
    {
        const string text = "marcador privacidad 067";
        var photo = new PrivatePhoto();
        var classifier = new VisionDouble([]);
        var traces = new QueryTraceCapture();
        await using var host = MarketApiFactory.CreateOffline(services =>
        {
            ConfigureVision(services, photo, classifier);
            services.AddSingleton<IOficioTextDetector>(new FixedTextDetector());
            traces.Configure(services);
        }, QueryLeakDetector.VerboseSettings);
        using var client = Authenticate(host, photo.Owner);
        var input = JsonSerializer.Serialize(new { texto = text, archivoId = photo.Id.ToString("N"), consentimientoAnalisisFoto = true });

        var logs = await ConsoleCapture.RunAsync(async () =>
        {
            for (var i = 0; i < 10; i++)
            {
                using var accepted = await PostAsync(client, input);
                Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            }

            using var limited = await PostAsync(client, input);
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
            Assert.True(limited.Headers.Contains("Retry-After"));
            var responseText = await limited.Content.ReadAsStringAsync();
            Assert.DoesNotContain(text, responseText, StringComparison.Ordinal);
            Assert.DoesNotContain(photo.Id.ToString("N"), responseText, StringComparison.Ordinal);
        });

        var spans = await traces.ReadServerSpansAsync();
        Assert.Equal(11, spans.Count);
        Assert.Contains(_path, logs, StringComparison.Ordinal);
        foreach (var actual in new[] { logs, JsonSerializer.Serialize(spans) })
        {
            Assert.DoesNotContain(text, actual, StringComparison.Ordinal);
            Assert.DoesNotContain(photo.Id.ToString("N"), actual, StringComparison.Ordinal);
            Assert.DoesNotContain(photo.Owner, actual, StringComparison.Ordinal);
        }

        Assert.Equal(0, photo.Reads);
        Assert.Equal(0, classifier.Calls);
    }

    private static BsonDocument Trade(string key, string name, bool active) =>
        new() { ["clave"] = key, ["nombre"] = name, ["modalidad"] = "domicilio", ["activo"] = active };

    private static void ConfigureVision(IServiceCollection services, PrivatePhoto media, VisionDouble classifier)
    {
        services.AddSingleton<IMediaApi>(media);
        services.AddSingleton<IClasificadorDeFoto>(classifier);
        services.AddSingleton<IVisionQuota>(new OpenQuota());
        services.AddSingleton(new VisionTradeMap([new("pipe", "plo", 1), new("wire", "ele", 1)]));
    }

    private static HttpClient Authenticate(MarketApiFactory host, string subject)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            GatewayTestSupport.IssueToken(sub: subject, key: Convert.FromBase64String(MarketApiFactory.SigningKeyBase64)));
        return client;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        return await client.PostAsync(new Uri(_path, UriKind.Relative), content);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonElement.Parse(await response.Content.ReadAsStringAsync());

    private sealed class VisionDouble(VisionTag[]? tags, bool retry = false) : IClasificadorDeFoto
    {
        public int Calls { get; private set; }

        public Task<VisionAnswer> ClassifyAsync(byte[] jpeg, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new VisionAnswer(tags, retry));
        }
    }

    private sealed class PrivatePhoto : IMediaApi
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Owner { get; } = Guid.NewGuid().ToString("D");
        public int Reads { get; private set; }

        public Task<bool> IsReadyAndOwnedByAsync(Guid fileId, string ownerId, CancellationToken cancellationToken) =>
            Task.FromResult(fileId == Id && ownerId == Owner);

        public Task<bool> IsReadyOwnedAndUsedForAsync(Guid fileId, string ownerId, string use, CancellationToken cancellationToken) =>
            Task.FromResult(fileId == Id && ownerId == Owner && use == "solicitud");

        public Task<byte[]?> ReadOwnReducedRequestPhotoAsync(Guid fileId, string ownerId, CancellationToken cancellationToken)
        {
            Reads++;
            return Task.FromResult<byte[]?>(fileId == Id && ownerId == Owner ? [255, 216, 255, 217] : null);
        }

        public Task<IReadOnlyList<(Guid FileId, Uri Url, DateTimeOffset ExpiresAt)>> CreateReadLinksAsync(
            IReadOnlyList<Guid> fileIds, string use, string requesterSub, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class FixedTextDetector : IOficioTextDetector
    {
        public Task<IReadOnlyList<(string Clave, string Nombre)>> DetectAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<(string, string)>>([("plo", "Plomería")]);
    }

    private sealed class OpenQuota(VisionAdmission result = VisionAdmission.Reserved) : IVisionQuota
    {
        public Task<VisionAdmission> ReserveAsync(string subject, CancellationToken cancellationToken) => Task.FromResult(result);
    }

    private sealed class VisionFixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
