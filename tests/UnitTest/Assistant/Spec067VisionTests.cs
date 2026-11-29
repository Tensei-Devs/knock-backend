using System.Net;
using System.Net.Http.Json;
using Azure.Core;
using Knock.Market.Api.Modules.Assistant.Services;
using Xunit;

namespace Knock.UnitTest.Assistant;

public sealed class Spec067VisionTests
{
    [Fact]
    public async Task VisionSendsOnlyJpegWithManagedIdentityScope_CA_067_02()
    {
        byte[] photo = [255, 216, 255, 217];
        using var transport = new VisionTransport(photo);
        using var http = new HttpClient(transport);
        var identity = new VisionIdentity();
        using var client = new AzureVisionClassifier(http, identity, new VisionOptions { Endpoint = "https://knock-test.cognitiveservices.azure.com" });
        var answer = await client.ClassifyAsync(photo, CancellationToken.None);

        var tag = Assert.Single(Assert.IsType<VisionTag[]>(answer.Tags));
        Assert.Equal("pipe", tag.Name);
        Assert.Equal(0.9, tag.Confidence);
        Assert.Equal("https://cognitiveservices.azure.com/.default", Assert.Single(identity.Scopes));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    public async Task VisionFailuresProduceNoTagsAndOnlyTransientFailuresRetry_CA_067_05(HttpStatusCode status, bool retry)
    {
        byte[] photo = [255, 216, 255, 217];
        using var transport = new VisionTransport(photo, status);
        using var http = new HttpClient(transport);
        using var client = new AzureVisionClassifier(http, new VisionIdentity(), new VisionOptions { Endpoint = "https://knock-test.cognitiveservices.azure.com" });

        var result = await client.ClassifyAsync(photo, CancellationToken.None);

        Assert.Null(result.Tags);
        Assert.Equal(retry, result.Retry);
    }

    [Fact]
    public void RankingIgnoresDisabledTradesAndUsesTheMaximumWeightedScore_CA_067_06_CA_067_07_CA_067_13()
    {
        var table = new VisionTradeMap([new("pipe", "plo", 0.5), new("tap", "plo", 0.9), new("wire", "ele", 1)]);
        VisionTag[] tags = [new("pipe", 1), new("tap", 0.8), new("wire", 0.99)];
        (string, string)[] active = [("plo", "Plomería")];
        var result = Assert.Single(table.Rank(tags, active, 0.6));
        Assert.Equal("plo", result.OficioClave);
        Assert.Equal(0.72, result.Puntaje!.Value, 2);
        Assert.Empty(table.Rank(tags, active, 0.8));
        Assert.Throws<InvalidDataException>(() => new VisionTradeMap([new("pipe", "plo", 1), new("PIPE", "plo", 0.9)]));
        Assert.Throws<InvalidDataException>(() => new VisionTradeMap([new("pipe", "plo", 1.1)]));
    }

    [Fact]
    public void FiveFailuresOpenTheCircuitForSixtySeconds_CA_067_05()
    {
        var clock = new AiClock(DateTimeOffset.UtcNow);
        var circuit = new VisionCircuit(clock);
        for (var i = 0; i < 5; i++)
        {
            Assert.True(circuit.TryEnter());
            circuit.Record(success: false);
        }

        Assert.False(circuit.TryEnter());
        clock.Now = clock.Now.AddSeconds(60);
        Assert.True(circuit.TryEnter());
    }

    private sealed class VisionTransport(byte[] photo, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/computervision/imageanalysis:analyze?api-version=2024-02-01&features=tags&language=en", request.RequestUri!.PathAndQuery);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.False(request.Headers.Contains("Ocp-Apim-Subscription-Key"));
            Assert.Equal("image/jpeg", request.Content?.Headers.ContentType?.MediaType);
            Assert.Equal(photo, await request.Content!.ReadAsByteArrayAsync(cancellationToken));
            return new HttpResponseMessage(status)
            {
                Content = JsonContent.Create(new { tagsResult = new { values = new[] { new { name = "pipe", confidence = 0.9 } } } }),
            };
        }
    }

    private sealed class VisionIdentity : TokenCredential
    {
        public string[] Scopes { get; private set; } = [];

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            Scopes = requestContext.Scopes;
            return new AccessToken("synthetic-vision-identity", DateTimeOffset.UtcNow.AddMinutes(5));
        }

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }
}
