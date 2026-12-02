using System.Text.Json;
using System.Text.Json.Serialization;

namespace Knock.Messaging.Api.Modules.Avisos.Dtos;

/// <summary>Cuerpo de <c>POST /api/v1/interno/avisos</c> (spec 037, R-11). <c>Horas</c> solo lo lleva <c>visita_recordatorio</c> (24 o 1, spec 054, TAR-03). Cualquier otro campo (texto libre) queda en <see cref="Extra"/> y el validador lo rechaza con 422.</summary>
internal sealed record AvisoInterno(string? EventoId, string? Tipo, string? DestinatarioId, string? Rol, string? Recurso, string? Sid, int? Horas = null)
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }
}
