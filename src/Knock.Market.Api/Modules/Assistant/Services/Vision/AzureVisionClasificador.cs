using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Knock.Market.Api.Modules.Assistant.Data;
using Microsoft.Extensions.Options;

namespace Knock.Market.Api.Modules.Assistant.Services.Vision;

/// <summary>Cortacircuito por réplica de la llamada a Azure AI Vision (spec 067, R-05): tras 5 fallos seguidos se abre 60 segundos.</summary>
internal sealed class CortacircuitoDeVision(TimeProvider clock)
{
    internal const int FailuresToOpen = 5;
    internal static readonly TimeSpan OpenDuration = TimeSpan.FromSeconds(60);

    private readonly Lock _gate = new();
    private int _failures;
    private DateTimeOffset _openUntil = DateTimeOffset.MinValue;

    public bool Abierto
    {
        get
        {
            lock (_gate)
            {
                return clock.GetUtcNow() < _openUntil;
            }
        }
    }

    public void Registrar(bool exito)
    {
        lock (_gate)
        {
            _failures = exito ? 0 : _failures + 1;
            if (_failures >= FailuresToOpen)
            {
                _openUntil = clock.GetUtcNow() + OpenDuration;
                _failures = 0;
            }
        }
    }
}

/// <summary>
/// Único punto que conoce a Azure AI Vision (análisis de imágenes 4.0, solo <c>tags</c>; spec 067, R-04, R-05 y R-15). Envía los bytes de la foto en el cuerpo, con la identidad administrada del servicio
/// (no existe ninguna llave). Tiempo total acotado, un reintento ante 429, 5xx o error de red si el tiempo alcanza, y cortacircuito. Nunca registra la foto, las etiquetas ni el cuerpo de un error.
/// </summary>
internal sealed partial class AzureVisionClasificador(
    HttpClient http, IOptions<SugerenciaOficioOptions> options, CortacircuitoDeVision breaker, TimeProvider clock, TokenCredential credential, ILogger<AzureVisionClasificador> logger) : IClasificadorDeFoto
{
    private const string _scope = "https://cognitiveservices.azure.com/.default";
    private static readonly TimeSpan _maxRetryAfter = TimeSpan.FromSeconds(2);

    public async Task<(IReadOnlyList<EtiquetaDeFoto>? Labels, ReservaDeSugerencia? RetryDenied)> ClasificarAsync(
        ReadOnlyMemory<byte> jpeg, Func<CancellationToken, Task<ReservaDeSugerencia>> reserveRetry, CancellationToken cancellationToken)
    {
        if (breaker.Abierto)
        {
            return (null, null);
        }

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(options.Value.TiempoMaximoSegundos), clock);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        IReadOnlyList<EtiquetaDeFoto>? labels = null;
        try
        {
            var attempt = await SendOnceAsync(jpeg, timeout.Token);
            if (attempt.Retryable && attempt.RetryAfter <= _maxRetryAfter)
            {
                await Task.Delay(attempt.RetryAfter, clock, timeout.Token);
                timeout.Token.ThrowIfCancellationRequested();
                var reservation = await reserveRetry(timeout.Token);
                if (reservation != ReservaDeSugerencia.Reservada)
                {
                    breaker.Registrar(false);
                    return (null, reservation);
                }

                attempt = await SendOnceAsync(jpeg, timeout.Token);
            }

            labels = attempt.Labels;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or AuthenticationFailedException && !cancellationToken.IsCancellationRequested)
        {
            LogFailure(logger, ex.GetType().Name);
        }

        breaker.Registrar(labels is not null);
        return (labels, null);
    }

    private async Task<Attempt> SendOnceAsync(ReadOnlyMemory<byte> jpeg, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = await credential.GetTokenAsync(new TokenRequestContext([_scope]), cancellationToken);
        var address = $"computervision/imageanalysis:analyze?api-version={Uri.EscapeDataString(options.Value.Vision.VersionApi)}&features=tags&language=en";
        using var content = new ReadOnlyMemoryContent(jpeg);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, UriKind.Relative)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            LogFailure(logger, ex.GetType().Name);
            return new Attempt(null, true, TimeSpan.Zero);
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                var labels = await ParseAsync(response, cancellationToken);
                if (labels is null)
                {
                    LogFailure(logger, "UnreadableBody");
                }

                return new Attempt(labels, false, TimeSpan.Zero);
            }

            LogFailure(logger, ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture));
            var transient = response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
            return new Attempt(null, transient, response.Headers.RetryAfter?.Delta ?? TimeSpan.Zero);
        }
    }

    private static async Task<IReadOnlyList<EtiquetaDeFoto>?> ParseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var labels = new List<EtiquetaDeFoto>();
            foreach (var item in document.RootElement.GetProperty("tagsResult").GetProperty("values").EnumerateArray())
            {
                if (item.GetProperty("name").GetString() is { Length: > 0 } name)
                {
                    labels.Add(new EtiquetaDeFoto(name, Math.Clamp(item.GetProperty("confidence").GetDouble(), 0, 1)));
                }
            }

            return labels;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Azure AI Vision call failed ({Reason}).")]
    private static partial void LogFailure(ILogger logger, string reason);

    private sealed record Attempt(IReadOnlyList<EtiquetaDeFoto>? Labels, bool Retryable, TimeSpan RetryAfter);
}
