namespace Knock.Market.Api.Modules.Requests.Dtos;

/// <summary>Cuerpo de <c>DELETE /api/v1/tecnicos/me</c> (spec 046, PRO-D01): la confirmación es el texto exacto <c>ELIMINAR</c>.</summary>
internal sealed record DeleteTechnicianBody(string? Confirmacion)
{
    public const int MaxBodyBytes = 1024;
    public const string ConfirmationText = "ELIMINAR";
}
