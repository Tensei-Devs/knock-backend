using Knock.Identity.Api.Common.Errors;
using Knock.Identity.Api.Modules.Safety.Data;
using Knock.Identity.Api.Modules.Safety.Domain;
using Knock.Identity.Api.Modules.Safety.Dtos;
using Knock.Identity.Api.Modules.Usuarios;
using MongoDB.Bson;

namespace Knock.Identity.Api.Modules.Safety.Services;

/// <summary>Cómo terminó bloquear a alguien.</summary>
internal enum BlockOutcome
{
    Blocked,
    Yourself,
}

/// <summary>
/// Bloqueos entre personas (spec 043, BLO-01 a BLO-03). La persona de cada operación es siempre la del <c>sub</c> del token (R-24). Bloquear a alguien que no existe es 404 y bloquear a
/// quien ya se bloqueó, 409; no se puede bloquear a uno mismo. A la persona bloqueada no se le avisa (R-17). Los efectos sobre mensajes, solicitudes y búsquedas en otros servicios
/// se aplican con los eventos <c>BloqueoCreado</c> y <c>BloqueoEliminado</c> (R-23), que el almacén deja en la bandeja de salida (spec 054) en la misma transacción que el bloqueo. No toca MongoDB.
/// </summary>
internal sealed class BlockService(BloqueosStore store, IUsuariosApi users, MessagingBlockClient messaging, TimeProvider clock)
{
    private const string _publicNameFallback = "Usuario de Knock";

    /// <summary>Bloquea a la persona (ya validada como GUID). Lanza 404 <c>user_not_found</c> o 409 <c>already_blocked</c>.</summary>
    public async Task<BlockOutcome> BlockAsync(string sub, string targetId, CancellationToken cancellationToken)
    {
        if (string.Equals(sub, targetId, StringComparison.OrdinalIgnoreCase))
        {
            return BlockOutcome.Yourself;
        }

        if (await users.FindPublicUserAsync(targetId, cancellationToken) is null)
        {
            throw new DomainException(DomainErrorKind.NotFound, "The person does not exist.", SafetyErrorCodes.UserNotFoundCode);
        }

        await AddAsync(sub, targetId, cancellationToken);

        return BlockOutcome.Blocked;
    }

    public async Task<ChatBlockCreated> BlockFromChatAsync(string sub, ObjectId conversationId, CancellationToken cancellationToken)
    {
        var (target, label) = await messaging.GetAsync(sub, conversationId, cancellationToken);
        var id = await AddAsync(sub, target, cancellationToken, label);
        return new ChatBlockCreated(id.ToString());
    }

    private async Task<ObjectId> AddAsync(string sub, string target, CancellationToken cancellationToken, string? label = null) =>
        await store.AddAsync(sub, target, clock.GetUtcNow().UtcDateTime, cancellationToken, label)
        ?? throw new DomainException(DomainErrorKind.Conflict, "The person is already blocked.", SafetyErrorCodes.AlreadyBlockedCode);

    /// <summary>Quita el bloqueo; lanza 404 <c>block_not_found</c> si no había.</summary>
    public async Task UnblockAsync(string sub, string targetId, CancellationToken cancellationToken)
    {
        if (!await store.RemoveAsync(sub, targetId, clock.GetUtcNow().UtcDateTime, cancellationToken))
        {
            throw BlockNotFound();
        }
    }

    public async Task UnblockByIdAsync(string sub, ObjectId blockId, CancellationToken cancellationToken)
    {
        if (!await store.RemoveAsync(sub, blockId, clock.GetUtcNow().UtcDateTime, cancellationToken))
        {
            throw BlockNotFound();
        }
    }

    private static DomainException BlockNotFound() =>
        new(DomainErrorKind.NotFound, "There is no such block.", SafetyErrorCodes.BlockNotFoundCode);

    public async Task<ChatBlockedPage> ListChatAsync(string sub, BlocksQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await store.ListAsync(sub, SafetyCursor.Parse(query.Cursor), query.Limite + 1, cancellationToken, chat: true);
        var items = rows.Take(query.Limite).Select(row => new ChatBlockedItem(row.RecordId.ToString(), row.Label!, row.CreatedAtUtc)).ToArray();
        return new ChatBlockedPage(items, rows.Count > query.Limite ? items[^1].BloqueoId : null);
    }

    /// <summary>Las personas bloqueadas por quien llama, con su nombre público. Un cursor que no se puede leer lanza 400 (<c>invalid_safety_cursor</c>).</summary>
    public async Task<BlockedPage> ListAsync(string sub, BlocksQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await store.ListAsync(sub, SafetyCursor.Parse(query.Cursor), query.Limite + 1, cancellationToken);
        var page = rows.Take(query.Limite).ToList();
        var items = new List<BlockedPerson>(page.Count);
        foreach (var row in page)
        {
            var person = await users.FindPublicUserAsync(row.BlockedId, cancellationToken);
            items.Add(new BlockedPerson(row.BlockedId, string.IsNullOrWhiteSpace(person?.Name) ? _publicNameFallback : person.Name, row.CreatedAtUtc, row.RecordId.ToString()));
        }

        return new BlockedPage(items, rows.Count > query.Limite ? page[^1].RecordId.ToString() : null);
    }
}
