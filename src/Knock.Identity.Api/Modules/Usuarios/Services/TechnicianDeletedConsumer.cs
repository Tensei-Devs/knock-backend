using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Knock.Identity.Api.Modules.Usuarios.Data;

namespace Knock.Identity.Api.Modules.Usuarios.Services;

/// <summary>
/// Cuerpo de <c>POST /api/v1/interno/tecnicos-eliminados</c> (spec 046, PRO-D01): <c>TecnicoEliminado</c> que Mercado entrega desde su bandeja de salida. Solo el identificador de la cuenta (su <c>sub</c>).
/// Cualquier otro campo queda en <see cref="Extra"/> y el validador lo rechaza con 422.
/// </summary>
internal sealed record TechnicianDeletedEventBody(string? EventoId, string? Tipo, string? UsuarioId)
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }
}

/// <summary>Formato de <c>POST /api/v1/interno/tecnicos-eliminados</c>: tipo del catálogo, identificador del evento de caracteres seguros, <c>sub</c> con forma de UUID y sin campos de más; si no, 422 sin repetir el valor.</summary>
internal sealed class TechnicianDeletedEventBodyValidator : AbstractValidator<TechnicianDeletedEventBody>
{
    public const string FormatReason = "The value is not valid.";

    public TechnicianDeletedEventBodyValidator()
    {
        RuleFor(x => x.EventoId).Must(value => value is { Length: > 0 and <= 100 } && value.All(c => char.IsAsciiLetterOrDigit(c) || c is ':' or '-' or '_')).WithMessage(FormatReason);
        RuleFor(x => x.Tipo).Equal(TechnicianDeletedConsumer.EventType).WithMessage(FormatReason);
        RuleFor(x => x.UsuarioId).Must(value => value is { Length: 36 } && Guid.TryParseExact(value, "D", out _)).WithMessage(FormatReason);
        RuleFor(x => x.Extra).Must(extra => extra is null || extra.Count == 0).WithMessage(FormatReason);
    }
}

/// <summary>
/// Consumidor de <c>TecnicoEliminado</c> (spec 046, PRO-D01): deja <c>usuarios.esTecnico = false</c> y borra el perfil de la caché. No toca las sesiones ni el usuario de Firebase: la cuenta sigue activa como cliente
/// (CA-E02, FIR-01). Idempotente: una cuenta que ya no es técnica o que no existe no cambia nada.
/// </summary>
internal sealed class TechnicianDeletedConsumer(ITechnicianMarkStore store, ProfileCacheInvalidator cache, TimeProvider clock)
{
    public const string EventType = "TecnicoEliminado";

    public async Task ConsumeAsync(TechnicianDeletedEventBody evento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evento);
        await store.UnmarkTechnicianAsync(evento.UsuarioId!, clock.GetUtcNow().UtcDateTime, cancellationToken);
        _ = await cache.TryForgetAsync(evento.UsuarioId!, cancellationToken);
    }
}
