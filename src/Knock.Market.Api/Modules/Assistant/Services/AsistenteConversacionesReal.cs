using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Knock.Market.Api.Common.Bandeja;

namespace Knock.Market.Api.Modules.Assistant.Services;

/// <summary>
/// Puerto real de conversaciones (spec 052, enmienda 2026-11-30, R-E02 y R-E05): pide el texto a Mensajería con la credencial de servicio de Mercado (<c>Services:Messaging</c>) y la persona en el claim
/// <c>usuarioId</c>. 404 es «no participa» (403 en ASI-02 y ASI-03); sin dirección o sin clave, sin respuesta en 3 s, otro estado o cuerpo ilegible, no disponible (503). El texto no se guarda, no se
/// cachea ni se registra. Solo se registra con el asistente encendido.
/// </summary>
internal sealed class AsistenteConversacionesReal(IHttpClientFactory clients, IConfiguration configuration, TimeProvider clock) : IConversacionesAsistente
{
    public const string ClientName = "asistente-mensajeria";
    public const string Permission = "conversacion_texto";
    private const string _personClaim = "usuarioId";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);
    private static readonly ConversationAccess _unavailable = new(ConversationAccessStatus.Unavailable, string.Empty);
    private static readonly ConversationAccess _notParticipant = new(ConversationAccessStatus.NotParticipant, string.Empty);

    public async Task<ConversationAccess> GetForTechnicianAsync(string conversationId, string sub, CancellationToken cancellationToken)
    {
        if (EntregaServicio.ReadBaseUri(configuration, EntregaOpinionModerada.MessagingBaseUrlConfigurationKey) is not { } baseUri
            || EntregaServicio.ReadKey(configuration, EntregaOpinionModerada.MessagingKeyConfigurationKey) is not { } key)
        {
            return _unavailable;
        }

        var path = $"api/v1/interno/conversaciones/{Uri.EscapeDataString(conversationId)}/texto";
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, path));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", EntregaServicio.IssueToken(key, EntregaOpinionModerada.MessagingAudience, Permission, clock, new Dictionary<string, string> { [_personClaim] = sub }));
        try
        {
            using var http = clients.CreateClient(ClientName);
            http.Timeout = Timeout;
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return response.StatusCode == HttpStatusCode.NotFound ? _notParticipant : _unavailable;
            }

            var body = await response.Content.ReadFromJsonAsync<Answer>(cancellationToken);
            return body?.Mensajes is { } messages && messages.All(IsValid) ? new ConversationAccess(ConversationAccessStatus.Ok, Transcript(messages)) : _unavailable;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException && !cancellationToken.IsCancellationRequested)
        {
            return _unavailable;
        }
    }

    private static bool IsValid(Message? message) => message is { Autor: "cliente" or "tecnico", Texto: not null };

    /// <summary>
    /// Una línea por mensaje, del más antiguo al más reciente. El cliente de IA recorta por el final (spec 024, R-06), así que aquí se quitan los más antiguos para que lo reciente nunca se pierda.
    /// </summary>
    private static string Transcript(IReadOnlyList<Message?> messages)
    {
        var lines = messages.Select(m => $"{m!.Autor}: {m.Texto}").ToList();
        var length = lines.Sum(line => line.Length + 1) - 1;
        var first = 0;
        while (length > AiClient.MaxInputChars && first < lines.Count)
        {
            length -= lines[first++].Length + 1;
        }

        return new StringBuilder().AppendJoin('\n', lines.Skip(first)).ToString();
    }

    private sealed record Answer(IReadOnlyList<Message?>? Mensajes);

    private sealed record Message(string? Autor, string? Texto);
}
