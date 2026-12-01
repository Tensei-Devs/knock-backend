using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Knock.Identity.Api.Modules.Usuarios.Data;

namespace Knock.Identity.Api.Modules.Usuarios.Services;

/// <summary>
/// Cuerpo de <c>POST /api/v1/interno/tecnicos-registrados</c> (spec 046, R-39): <c>TecnicoRegistrado</c> que Mercado entrega desde su bandeja de salida. Solo el identificador de la cuenta (su <c>sub</c>):
/// nunca el nombre, la colonia ni los oficios. Cualquier otro campo queda en <see cref="Extra"/> y el validador lo rechaza con 422.
/// </summary>
internal sealed record TechnicianRegisteredEventBody(string? EventoId, string? Tipo, string? UsuarioId)
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }
}

/// <summary>Formato de <c>POST /api/v1/interno/tecnicos-registrados</c>: tipo del catálogo, identificador del evento de caracteres seguros, <c>sub</c> con forma de UUID y sin campos de más; si no, 422 sin repetir el valor.</summary>
internal sealed class TechnicianRegisteredEventBodyValidator : AbstractValidator<TechnicianRegisteredEventBody>
{
    public const string FormatReason = "The value is not valid.";

    public TechnicianRegisteredEventBodyValidator()
    {
        RuleFor(x => x.EventoId).Must(value => value is { Length: > 0 and <= 100 } && value.All(c => char.IsAsciiLetterOrDigit(c) || c is ':' or '-' or '_')).WithMessage(FormatReason);
        RuleFor(x => x.Tipo).Equal(TechnicianRegisteredConsumer.EventType).WithMessage(FormatReason);
        RuleFor(x => x.UsuarioId).Must(value => value is { Length: 36 } && Guid.TryParseExact(value, "D", out _)).WithMessage(FormatReason);
        RuleFor(x => x.Extra).Must(extra => extra is null || extra.Count == 0).WithMessage(FormatReason);
    }
}

/// <summary>
/// Consumidor de <c>TecnicoRegistrado</c> (spec 046, R-39): marca <c>usuarios.esTecnico = true</c> en la cuenta y borra su perfil de la caché. Es idempotente: marcar una cuenta ya marcada no cambia nada
/// (ni su <c>version</c>), así que reintentar es seguro. Una cuenta que no existe no es error: no hay nada que marcar.
/// </summary>
internal sealed class TechnicianRegisteredConsumer(ITechnicianMarkStore store, ProfileCacheInvalidator cache, TimeProvider clock)
{
    public const string EventType = "TecnicoRegistrado";

    public async Task ConsumeAsync(TechnicianRegisteredEventBody evento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await store.MarkTechnicianAsync(evento.UsuarioId!, clock.GetUtcNow().UtcDateTime, cancellationToken);
        _ = await cache.TryForgetAsync(evento.UsuarioId!, cancellationToken);
    }
}
