namespace Knock.Contracts.Accounts;

/// <summary>
/// Respuesta de <c>GET /api/v1/interno/cuentas/{usuarioId}/eliminacion/verificacion</c> de cada servicio (spec 039, ELI-02): <see cref="Pendiente"/> es <see langword="false"/> solo si el servicio ya no guarda
/// datos personales ni archivos de esa persona. Nunca lleva datos de la persona.
/// </summary>
public sealed record VerificacionDeEliminacion(bool Pendiente);
