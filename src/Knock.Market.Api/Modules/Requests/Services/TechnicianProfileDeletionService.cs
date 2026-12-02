using Knock.Market.Api.Common.Bandeja;
using Knock.Market.Api.Modules.Requests.Data;
using Knock.Market.Api.Modules.Requests.Domain;
using Knock.Market.Api.Modules.Tecnicos;
using MongoDB.Bson;

namespace Knock.Market.Api.Modules.Requests.Services;

/// <summary>Resultado de <see cref="TechnicianProfileDeletionService.DeleteAsync"/>.</summary>
internal enum TechnicianDeletionStatus
{
    Deleted,
    NotATechnician,
    NotAllowed,
}

/// <summary>
/// Dejar de ser técnico (spec 046, PRO-D01 y PRO-D02): quita solo el perfil profesional y conserva la cuenta. Con una visita <c>en_curso</c> no se permite. Retira las cotizaciones abiertas, cancela como tardías las visitas
/// <c>confirmada</c> (que avisan a la otra parte), deja en la bandeja los avisos de texto fijo <c>tecnico_no_disponible</c> a los clientes afectados y el evento <c>TecnicoEliminado</c> (Identidad deja <c>esTecnico</c> en falso y
/// Mensajería cierra las conversaciones), y por último oculta y anonimiza el perfil. Cada paso es idempotente y el perfil se quita al final: si algo falla, repetir la llamada termina el trabajo.
/// </summary>
internal sealed class TechnicianProfileDeletionService(AccountDataStore store, VisitScheduleStore visits, ITecnicosApi technicians, TimeProvider clock)
{
    public async Task<TechnicianDeletionStatus> DeleteAsync(string sub, CancellationToken cancellationToken)
    {
        if (await technicians.FindProfileIdAsync(sub, cancellationToken) is not { } profileId)
        {
            return TechnicianDeletionStatus.NotATechnician;
        }

        if (await store.HasVisitInProgressAsTechnicianAsync(sub, cancellationToken))
        {
            return TechnicianDeletionStatus.NotAllowed;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var notices = (await store.ClientsOfTechnicianAsync(sub, cancellationToken))
            .Select(client => EntregaAvisoNoDisponible.Document(sub, client.ClientId, DatosDeAviso.Client, EntregaAvisoNoDisponible.TechnicianNotice, client.RequestId, now));
        await store.WriteOutboxOnceAsync(
            [.. notices, DocumentoDeBandeja.Nuevo($"{EntregaTecnicoEliminado.EventType}:{sub}:{profileId}", EntregaTecnicoEliminado.EventType, sub, new BsonDocument { { "usuarioId", sub } }, now)],
            cancellationToken);
        foreach (var visit in await store.ConfirmedVisitsOfTechnicianAsync(sub, cancellationToken))
        {
            await visits.CancelAsync(visit, VisitScheduleRules.ProposedByTechnician, AccountDataStore.AccountDeletedReason, true, now, cancellationToken);
        }

        await store.WithdrawQuotesAsync(sub, now, cancellationToken);
        await technicians.RemoveProfileAsync(sub, cancellationToken);
        return TechnicianDeletionStatus.Deleted;
    }
}
