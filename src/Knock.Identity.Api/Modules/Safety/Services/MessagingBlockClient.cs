using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Knock.Identity.Api.Common.Errors;
using Knock.Identity.Api.Hosting;
using Knock.Identity.Api.Hosting.Procesos.Outbox;
using Knock.Identity.Api.Modules.Safety.Domain;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using OpenTelemetry;

namespace Knock.Identity.Api.Modules.Safety.Services;

/// <summary>Resuelve una contraparte con la credencial privada de Identidad (spec 066, R-02 y R-11).</summary>
internal sealed class MessagingBlockClient(IHttpClientFactory clients, IOptions<EntregaInternaOptions> options, TimeProvider clock)
{
    public const string ClientName = "safety-messaging-counterparts";
    internal const string RoutePrefix = "/api/v1/interno/conversaciones/";
    internal const string RouteSuffix = "/contraparte";

    public async Task<(string UserId, string Label)> GetAsync(string subject, ObjectId conversationId, CancellationToken cancellationToken)
    {
        using var client = clients.CreateClient(ClientName);
        if (client.BaseAddress is null || ServiceTokenIssuer.ReadKey(options.Value.Messaging.InternalKey) is not { } key)
        {
            throw Unavailable();
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"{RoutePrefix}{conversationId}{RouteSuffix}", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ServiceTokenIssuer.IssueForMessaging(
            key, "conversacion_contraparte", new Dictionary<string, string> { ["usuarioId"] = subject }, clock.GetUtcNow().UtcDateTime));
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new DomainException(DomainErrorKind.NotFound, "The conversation was not found.", SafetyErrorCodes.ConversationNotFoundCode);
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw Unavailable();
            }

            var counterpart = await response.Content.ReadFromJsonAsync<MessagingCounterpart>(cancellationToken);
            if (counterpart?.ContraparteUsuarioId is not { Length: 36 } id
                || !Guid.TryParseExact(id, "D", out _)
                || string.Equals(id, subject, StringComparison.OrdinalIgnoreCase)
                || counterpart.Etiqueta is not { Length: > 0 and <= 80 } label
                || label.Any(char.IsControl))
            {
                throw Unavailable();
            }

            return (id, label);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw Unavailable();
        }
    }

    private static DomainException Unavailable() =>
        new(DomainErrorKind.ServiceUnavailable, "The messaging service did not answer.", SafetyErrorCodes.MessagingUnavailableCode);

    private sealed record MessagingCounterpart(string? ContraparteUsuarioId, string? Etiqueta);
}


/// <summary>Conserva el span saliente de bloqueo con la plantilla de ruta, sin el identificador de conversación (spec 066, R-15).</summary>
internal sealed class MessagingBlockTraceRedactor : BaseProcessor<Activity>
{
    public override void OnEnd(Activity data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Kind != ActivityKind.Client
            || data.GetTagItem("url.full") is not string url
            || !Uri.TryCreate(url, UriKind.Absolute, out var address)
            || !address.AbsolutePath.StartsWith(MessagingBlockClient.RoutePrefix, StringComparison.Ordinal)
            || !address.AbsolutePath.EndsWith(MessagingBlockClient.RouteSuffix, StringComparison.Ordinal))
        {
            return;
        }

        data.SetTag("url.full", null);
        data.SetTag("http.route", MessagingBlockClient.RoutePrefix + "{conversacionId}" + MessagingBlockClient.RouteSuffix);
    }
}
