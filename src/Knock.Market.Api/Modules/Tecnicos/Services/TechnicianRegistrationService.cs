using Knock.Contracts.Catalog;
using Knock.Contracts.Moderation;
using Knock.Market.Api.Common.Crypto;
using Knock.Market.Api.Common.Moderation;
using Knock.Market.Api.Modules.Catalog;
using Knock.Market.Api.Modules.Tecnicos.Domain;
using Knock.Market.Api.Modules.Tecnicos.Dtos;
using MongoDB.Bson;

namespace Knock.Market.Api.Modules.Tecnicos.Services;

internal enum RegisterTechnicianStatus
{
    Created,
    AlreadyTechnician,
    TradeInvalid,
    ColoniaNotFound,
}

internal sealed record RegisterTechnicianOutcome(RegisterTechnicianStatus Status, TechnicianResponse? Technician = null);

/// <summary>Lo que se guarda al registrar: ya validado, con la dirección del taller cifrada y la ubicación aproximada (centro de la colonia).</summary>
internal sealed record NewTechnician(
    ObjectId Id,
    string Sub,
    string Nombre,
    IReadOnlyList<string> Oficios,
    string? OtroOficio,
    string Atencion,
    string? TallerDireccionCifrada,
    int? RadioKm,
    string ColoniaId,
    (double Latitude, double Longitude)? Centro,
    TechnicianProfileBody? Perfil,
    DateTime CreadoEn,
    string? ColoniaNombre = null);

internal interface ITechnicianProfileStore
{
    Task<bool> ExistsAsync(string sub, CancellationToken cancellationToken);

    /// <summary>Guarda el perfil. Devuelve <see langword="false"/> si el índice único de <c>usuarioId</c> ya tenía uno (dos registros a la vez, CA-69).</summary>
    Task<bool> InsertAsync(NewTechnician technician, CancellationToken cancellationToken);

    /// <summary>
    /// Deja en la bandeja de salida el aviso <c>TecnicoRegistrado</c> para que Identidad marque la cuenta como técnica (R-39 y enmienda 2026-11-30). El <c>_id</c> es determinista por cuenta: repetirlo no duplica el aviso,
    /// y se llama también cuando la persona ya tenía perfil, por si el primer aviso no llegó a escribirse.
    /// </summary>
    Task EnsureRegisteredEventAsync(string sub, DateTime atUtc, CancellationToken cancellationToken);
}

/// <summary>
/// Registro como técnico (spec 046, TEC-01, R-39): la persona es la del <c>sub</c>; el perfil nace <c>activo</c> y sin verificación (D-04), con
/// <c>disponibleHasta</c> en el momento del registro (apagado, D-05). Revisa que cada oficio esté activo y que la colonia exista en el catálogo.
/// </summary>
internal sealed class TechnicianRegistrationService(
    ITechnicianProfileStore store,
    ICatalogApi catalog,
    INeighborhoodCenterCatalog centers,
    FieldCipher cipher,
    TimeProvider clock,
    IContentModerator moderator)
{
    public async Task<RegisterTechnicianOutcome> RegisterAsync(string sub, RegisterTechnicianBody body, CancellationToken cancellationToken)
    {
        if (await store.ExistsAsync(sub, cancellationToken))
        {
            await store.EnsureRegisteredEventAsync(sub, clock.GetUtcNow().UtcDateTime, cancellationToken);
            return new RegisterTechnicianOutcome(RegisterTechnicianStatus.AlreadyTechnician);
        }

        var trades = body.Oficios!;
        var found = await Task.WhenAll(trades.Select(trade => catalog.FindActiveTradeAsync(trade, cancellationToken)));
        if (Array.Exists(found, trade => trade is null))
        {
            return new RegisterTechnicianOutcome(RegisterTechnicianStatus.TradeInvalid);
        }

        if (await catalog.FindNeighborhoodAsync(body.ColoniaId!, cancellationToken) is not { } neighborhood)
        {
            return new RegisterTechnicianOutcome(RegisterTechnicianStatus.ColoniaNotFound);
        }

        await moderator.EnsureAllowedAsync(cancellationToken, body.Nombre, body.OtroOficio, body.Perfil?.NombreNegocio, body.Perfil?.Descripcion);
        var center = await centers.FindNeighborhoodCenterAsync(body.ColoniaId!, cancellationToken);
        var id = ObjectId.GenerateNewId();
        var now = clock.GetUtcNow().UtcDateTime;
        var workshop = TechnicianRules.UsesWorkshop(body.Atencion) ? WorkshopAddressCipher.Encrypt(cipher, id, body.DireccionTaller!.Trim()) : null;
        var radius = TechnicianRules.VisitsHomes(body.Atencion) ? body.RadioKm : null;
        var technician = new NewTechnician(id, sub, body.Nombre!.Trim(), trades, body.OtroOficio?.Trim(), body.Atencion!, workshop, radius,
            ObjectId.Parse(body.ColoniaId).ToString(), center, Trimmed(body.Perfil), now, neighborhood.Nombre);
        var inserted = await store.InsertAsync(technician, cancellationToken);
        await store.EnsureRegisteredEventAsync(sub, now, cancellationToken);
        if (!inserted)
        {
            return new RegisterTechnicianOutcome(RegisterTechnicianStatus.AlreadyTechnician);
        }

        return new RegisterTechnicianOutcome(RegisterTechnicianStatus.Created, ToResponse(technician));
    }

    private static TechnicianProfileBody? Trimmed(TechnicianProfileBody? profile) =>
        profile is null ? null : new TechnicianProfileBody(Blank(profile.NombreNegocio), Blank(profile.Descripcion), profile.Anios);

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static TechnicianResponse ToResponse(NewTechnician t) =>
        new(t.Id.ToString(), t.Nombre, t.Oficios, t.OtroOficio, t.Atencion, t.RadioKm, t.ColoniaId, t.Perfil?.NombreNegocio, t.Perfil?.Descripcion,
            t.Perfil?.Anios, TechnicianRules.ActiveState, TechnicianRules.NoVerification, DisponibleHoy: false, t.CreadoEn);
}
