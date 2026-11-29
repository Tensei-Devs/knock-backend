using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;

namespace Knock.Market.Api.Modules.Assistant.Services;

internal sealed class VisionOptions
{
    public const string SectionName = "SugerenciaOficio";
    public bool Habilitado { get; init; }
    public string? Endpoint { get; init; }
    public string VersionApi { get; init; } = "2024-02-01";
    public double? Umbral { get; init; }
    public VisionLimits Limites { get; init; } = new();

    public Uri? AnalysisUri()
    {
        if (!Uri.TryCreate(Endpoint, UriKind.Absolute, out var endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps || !endpoint.IsDefaultPort
            || !endpoint.Host.EndsWith(".cognitiveservices.azure.com", StringComparison.OrdinalIgnoreCase)
            || endpoint.UserInfo.Length != 0 || endpoint.PathAndQuery != "/" || endpoint.Fragment.Length != 0
            || !DateOnly.TryParseExact(VersionApi, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            return null;
        }

        return new Uri(endpoint, $"/computervision/imageanalysis:analyze?api-version={VersionApi}&features=tags&language=en");
    }
}

internal sealed class VisionLimits
{
    public int LlamadasPorMes { get; init; } = 4000;
    public int LlamadasPorMinuto { get; init; } = 15;
    public int LlamadasPorPersonaPorDia { get; init; } = 5;
}

internal sealed record VisionTag(string? Name, double Confidence);
internal sealed record VisionAnswer(VisionTag[]? Tags, bool Retry = false);

internal interface IClasificadorDeFoto
{
    Task<VisionAnswer> ClassifyAsync(byte[] jpeg, CancellationToken cancellationToken);
}

internal sealed class AzureVisionClassifier(HttpClient http, TokenCredential identity, VisionOptions options) : IClasificadorDeFoto, IDisposable
{
    private static readonly TokenRequestContext _scope = new(["https://cognitiveservices.azure.com/.default"]);

    public async Task<VisionAnswer> ClassifyAsync(byte[] jpeg, CancellationToken cancellationToken)
    {
        if (options.AnalysisUri() is not { } endpoint)
        {
            return new(null);
        }

        try
        {
            var token = await identity.GetTokenAsync(_scope, cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(jpeg) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return new(null, response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500);
            }

            var result = await response.Content.ReadFromJsonAsync<AnalysisResponse>(cancellationToken);
            return new(result?.TagsResult?.Values);
        }
        catch (HttpRequestException)
        {
            return new(null, Retry: true);
        }
        catch (Exception exception) when (exception is AuthenticationFailedException or JsonException or NotSupportedException)
        {
            return new(null);
        }
    }

    public void Dispose() => http.Dispose();

    private sealed record AnalysisResponse(TagList? TagsResult);
    private sealed record TagList(VisionTag[]? Values);
}
