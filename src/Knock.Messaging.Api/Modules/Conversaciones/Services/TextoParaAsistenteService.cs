using Knock.Messaging.Api.Modules.Bloqueos;
using Knock.Messaging.Api.Modules.Conversaciones.Data;
using Knock.Messaging.Api.Modules.Conversaciones.Domain;
using Knock.Messaging.Api.Modules.Conversaciones.Dtos;
using MongoDB.Bson;

namespace Knock.Messaging.Api.Modules.Conversaciones.Services;

/// <summary>Texto de una conversación para el asistente del técnico (spec 052, enmienda 2026-11-30, R-E03 y R-E04). Nunca registra el texto ni la persona.</summary>
internal sealed class TextoParaAsistenteService(ConversacionesStore store, MensajesStore messages, IBloqueosApi blocks)
{
    private const int _pageSize = 100;

    /// <summary>404 uniforme si no existe, es ajena, quien pide es el cliente, está cerrada o hay un bloqueo.</summary>
    public async Task<TextoDeConversacionInterno> LeerAsync(string subject, string id, CancellationToken cancellationToken)
    {
        var conversation = id.Length == 24 && ObjectId.TryParse(id, out var parsed)
            ? await store.FindForParticipantAsync(parsed, subject, cancellationToken)
            : null;
        if (conversation is null
            || !TextoParaAsistente.PuedeLeer(conversation.RoleOf(subject), conversation.Estado, await blocks.AreBlockedAsync(conversation.ClienteId, conversation.TecnicoUsuarioId, cancellationToken)))
        {
            throw ConversacionErrors.NotFound();
        }

        var cut = new RecorteParaAsistente();
        PageCursor? after = null;
        while (true)
        {
            var page = await messages.ListAsync(conversation.Id, after, _pageSize, cancellationToken);
            if (!page.All(m => cut.Agregar(m.AutorRol, m.Texto)) || page.Count < _pageSize)
            {
                return new TextoDeConversacionInterno(cut.EnOrden());
            }

            after = new PageCursor(page[^1].CreadoEn, page[^1].Id);
        }
    }
}
