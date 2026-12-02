using System.Collections.Concurrent;
using Knock.Messaging.Api.Modules.Avisos.Domain;
using Knock.Messaging.Api.Modules.Avisos.Push;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Messaging.Api.Modules.Avisos.Data;

/// <summary>
/// Lee <c>preferencias_avisos</c> (spec 044 §6) para el despachador (spec 037, PRE-01): solo lectura, con una caché de un minuto por persona. El módulo Notices es el único que escribe la colección; aquí no se
/// importa su código (CA-037-10). Un registro ausente deja el valor por omisión del catálogo (<see cref="AvisoRules.PreferenceEnabled"/>). La caché está acotada: pasado el tope se vacía.
/// </summary>
internal sealed class PreferenciasDeAvisosStore(IMongoDatabase database, TimeProvider clock) : IPreferenciasDeAvisos
{
    public const string CollectionName = "preferencias_avisos";
    public static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(1);
    private const int _maxCached = 10_000;

    private readonly IMongoCollection<BsonDocument> _preferences = database.GetCollection<BsonDocument>(CollectionName);
    private readonly ConcurrentDictionary<string, (DateTime ExpiresAt, IReadOnlyDictionary<string, bool>? Stored)> _cache = new(StringComparer.Ordinal);

    public async Task<bool> IsEnabledAsync(string person, string category, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (!_cache.TryGetValue(person, out var entry) || entry.ExpiresAt <= now)
        {
            if (_cache.Count >= _maxCached)
            {
                _cache.Clear();
            }

            entry = (now + CacheLifetime, await ReadAsync(person, cancellationToken));
            _cache[person] = entry;
        }

        return AvisoRules.PreferenceEnabled(category, entry.Stored);
    }

    private async Task<IReadOnlyDictionary<string, bool>?> ReadAsync(string person, CancellationToken cancellationToken)
    {
        var document = await _preferences.Find(Builders<BsonDocument>.Filter.Eq("usuarioId", person)).Limit(1).FirstOrDefaultAsync(cancellationToken);
        return document is not null && document.TryGetValue("tipos", out var types) && types.IsBsonDocument
            ? types.AsBsonDocument.Where(e => e.Value.IsBoolean).ToDictionary(e => e.Name, e => e.Value.AsBoolean, StringComparer.Ordinal)
            : null;
    }
}
