using System.Text.Json;
using System.Text.Json.Serialization;

namespace Knock.Identity.Api.Modules.Safety.Dtos;

/// <summary>Un evento de Mercado sobre una visita y sus dos personas: solo identificadores.</summary>
internal interface IVisitPeopleEvent
{
    string? EventoId { get; }

    string? Tipo { get; }

    string? VisitaId { get; }

    string? ClienteId { get; }

    string? TecnicoUsuarioId { get; }

    Dictionary<string, JsonElement>? Extra { get; }
}

/// <summary>Cuerpo de <c>POST /api/v1/interno/reportes-visita-bloqueada</c>: <c>VisitaBloqueada</c> (spec 022, enmienda 2026-12-03). Cualquier otro campo queda en <see cref="Extra"/> y se rechaza con 422.</summary>
internal sealed record BlockedVisitEventBody(string? EventoId, string? Tipo, string? VisitaId, string? ClienteId, string? TecnicoUsuarioId) : IVisitPeopleEvent
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }
}
