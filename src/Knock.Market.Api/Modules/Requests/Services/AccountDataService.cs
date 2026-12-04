using Knock.Market.Api.Common.Accounts;
using Knock.Market.Api.Common.Bandeja;
using Knock.Market.Api.Modules.Requests.Data;
using Knock.Market.Api.Modules.Requests.Domain;
using Knock.Market.Api.Modules.Requests.Dtos;
using Knock.Market.Api.Modules.Tecnicos;
using MongoDB.Bson;
using MongoDB.Bson.IO;

namespace Knock.Market.Api.Modules.Requests.Services;

/// <summary>
/// Puerto de la anonimización de las opiniones que escribió una persona (spec 039, R-25; spec 051, R-16). Lo implementa el módulo Reviews: las marca <c>anonimizada</c>. No tiene sustituto
/// vacío a propósito: si falta el registro, la eliminación falla y se reintenta en vez de darse por hecha.
/// </summary>
internal interface IOpinionAnonymizer
{
    Task AnonymizeAsync(string sub, CancellationToken cancellationToken);
}

/// <summary>
/// Puerto del borrado de la lista de técnicos de confianza de una persona (spec 039, R-25). Lo implementa el módulo Trust. Sin sustituto vacío, como
/// <see cref="IOpinionAnonymizer"/>: si falta el registro, la eliminación falla y se reintenta.
/// </summary>
internal interface ITrustedTechniciansEraser
{
    Task EraseAsync(string sub, CancellationToken cancellationToken);

    /// <summary>Si la persona todavía tiene técnicos de confianza guardados (verificación, spec 039, ELI-02).</summary>
    Task<bool> HasAnyAsync(string sub, CancellationToken cancellationToken);
}

/// <summary>
/// Operaciones de Mercado sobre la cuenta de una persona (spec 039): pendientes (R-24), cancelación al programar la baja (R-25), exportación (R-22) y el consumo de
/// <c>CuentaEliminada</c>. Todas son idempotentes. Los registros no llevan identificadores de la persona ni texto de sus datos.
/// </summary>
internal sealed class AccountDataService(
    AccountDataStore store,
    CierreDeSolicitudStore requests,
    VisitScheduleStore visits,
    VisitCloseStore closing,
    ITecnicosApi technicians,
    IOpinionAnonymizer opinions,
    ITrustedTechniciansEraser trusted,
    IDeletedAccountStore deletedAccounts,
    IEnumerable<IAccountEraser> erasers,
    TimeProvider clock)
{
    public Task<AccountPendingResponse> PendingAsync(string sub, CancellationToken cancellationToken) => store.PendingAsync(sub, cancellationToken);

    /// <summary>Cancela las solicitudes abiertas y retira las cotizaciones pendientes de la persona; cada cierre avisa a la otra parte por el buzón de salida (R-25).</summary>
    public async Task CancelOpenAsync(string sub, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var id in await store.OpenRequestIdsAsync(sub, cancellationToken))
        {
            await requests.CloseAsync(id, sub, AccountDataStore.AccountDeletedReason, false, now, cancellationToken);
        }

        await store.WithdrawQuotesAsync(sub, now, cancellationToken);
    }

    /// <summary>Datos de la persona en Mercado como texto JSON (un archivo por servicio en el ZIP, R-22).</summary>
    public async Task<string> ExportJsonAsync(string sub, CancellationToken cancellationToken)
    {
        var document = await store.ExportAsync(sub, cancellationToken);
        if (await technicians.ExportProfileJsonAsync(sub, cancellationToken) is { } profile)
        {
            document.Add("perfilTecnico", BsonDocument.Parse(profile));
        }

        return document.ToJson(new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson });
    }

    /// <summary>
    /// Responde si Mercado todavía guarda datos personales de la persona (spec 039, ELI-02): texto, direcciones, fotos y archivos de sus solicitudes, notas de sus cotizaciones, su perfil de técnico, su lista de técnicos de
    /// confianza y lo que borra cada módulo. Solo lee. <see langword="false"/> significa que ya no queda nada.
    /// </summary>
    public async Task<bool> HasPersonalDataAsync(string sub, CancellationToken cancellationToken)
    {
        if (await store.HasPersonalDataAsync(sub, cancellationToken) || await technicians.HasPersonalDataAsync(sub, cancellationToken) || await trusted.HasAnyAsync(sub, cancellationToken))
        {
            return true;
        }

        foreach (var eraser in erasers)
        {
            if (await eraser.HasDataAsync(sub, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Los avisos de texto fijo a la contraparte de cada solicitud, cotización o visita de la persona (spec 039, ELI-04): <c>tecnico_no_disponible</c> a los clientes si era técnica y <c>cuenta_no_disponible</c> a los técnicos si era
    /// cliente. Sin nombre ni datos; un aviso por pareja (el <c>_id</c> es determinista y Mensajería usa el mismo para sus conversaciones).
    /// </summary>
    private async Task<List<BsonDocument>> UnavailableNoticesAsync(string sub, DateTime now, CancellationToken cancellationToken)
    {
        var notices = new List<BsonDocument>();
        foreach (var client in await store.ClientsOfTechnicianAsync(sub, cancellationToken))
        {
            notices.Add(EntregaAvisoNoDisponible.Document(sub, client.ClientId, DatosDeAviso.Client, EntregaAvisoNoDisponible.TechnicianNotice, client.RequestId, now));
        }

        foreach (var technician in await store.TechniciansOfClientAsync(sub, cancellationToken))
        {
            notices.Add(EntregaAvisoNoDisponible.Document(sub, technician.TechnicianUserId, DatosDeAviso.Technician, EntregaAvisoNoDisponible.AccountNotice, technician.ResourceId, now));
        }

        return notices;
    }

    /// <summary>
    /// Consume <c>CuentaEliminada</c>: cancela como tardías las visitas <c>confirmada</c> que queden, cierra lo abierto, borra lo personal de Mercado (incluida la lista de técnicos de confianza) y anonimiza las opiniones (R-25).
    /// </summary>
    public async Task AccountDeletedAsync(string sub, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        // Primero se anota a quién avisar: al cancelar y retirar cambian los estados con los que se les encuentra (spec 039, ELI-04).
        await store.WriteOutboxOnceAsync(await UnavailableNoticesAsync(sub, now, cancellationToken), cancellationToken);
        // La cuenta se anota antes de borrar: si algo falla, el barrido lo reintenta aunque el evento ya no se entregue (enmienda 2026-11-29 de la spec 020).
        await deletedAccounts.RegisterAsync(sub, now, cancellationToken);
        foreach (var visit in await store.ConfirmedVisitsAsync(sub, cancellationToken))
        {
            var by = string.Equals(visit.ClientId, sub, StringComparison.Ordinal) ? VisitScheduleRules.ProposedByClient : VisitScheduleRules.ProposedByTechnician;
            await visits.CancelAsync(visit, by, AccountDataStore.AccountDeletedReason, true, now, cancellationToken);
        }

        await CancelOpenAsync(sub, cancellationToken);
        // Antes de disociar: las fotos de trabajos que autorizó como cliente dejan de ser públicas.
        foreach (var visitId in await closing.PermittedByClientAsync(sub, cancellationToken))
        {
            await closing.WithdrawPermissionAsync(visitId, now, cancellationToken);
            await technicians.RetractVisitPhotosAsync(visitId, cancellationToken);
        }

        await store.AnonymizeAsync(sub, now, cancellationToken);
        await technicians.AnonymizeProfileAsync(sub, cancellationToken);
        await opinions.AnonymizeAsync(sub, cancellationToken);
        await trusted.EraseAsync(sub, cancellationToken);
        foreach (var eraser in erasers)
        {
            await eraser.EraseAsync(sub, cancellationToken);
        }

        await deletedAccounts.MarkErasedAsync(sub, now, cancellationToken);
    }
}
