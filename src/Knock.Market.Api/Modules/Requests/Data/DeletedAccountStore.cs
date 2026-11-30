using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Market.Api.Modules.Requests.Data;

/// <summary>Una cuenta eliminada cuyo borrado o disociación en Mercado aún no termina.</summary>
internal sealed record DeletedAccount(string Sub, DateTime DeletedAt, DateTime? ErasedAt, string? Pseudonym);

/// <summary>Registro de las cuentas eliminadas en Mercado (spec 020, enmienda del 2026-11-29). Existe para probar el barrido sin base de datos.</summary>
internal interface IDeletedAccountStore
{
    /// <summary>Anota la cuenta si no estaba; repetirlo no mueve la fecha.</summary>
    Task RegisterAsync(string sub, DateTime now, CancellationToken cancellationToken);

    /// <summary>Cuentas con el borrado sin terminar, primero la que lleva más tiempo sin intentarse.</summary>
    Task<IReadOnlyList<DeletedAccount>> PendingErasureAsync(int limit, CancellationToken cancellationToken);

    /// <summary>Cuentas ya borradas cuya eliminación es de <paramref name="deletedBefore"/> o antes.</summary>
    Task<IReadOnlyList<DeletedAccount>> DueForDissociationAsync(DateTime deletedBefore, int limit, CancellationToken cancellationToken);

    Task MarkAttemptAsync(string sub, DateTime now, CancellationToken cancellationToken);

    Task MarkErasedAsync(string sub, DateTime now, CancellationToken cancellationToken);

    /// <summary>El seudónimo de la cuenta: guarda <paramref name="candidate"/> si aún no tiene y devuelve el guardado.</summary>
    Task<string> PseudonymAsync(string sub, string candidate, CancellationToken cancellationToken);

    /// <summary>Borra el registro: desde aquí no queda relación entre la persona y el seudónimo.</summary>
    Task ForgetAsync(string sub, CancellationToken cancellationToken);
}

/// <summary>Colección <c>cuentas_eliminadas</c> de la base de Mercado: <c>_id</c> es el <c>sub</c> y el documento no guarda ningún otro dato de la persona.</summary>
internal sealed class DeletedAccountStore([FromKeyedServices(RequestsModuleExtensions.ModuleKey)] IMongoDatabase database) : IDeletedAccountStore
{
    public const string CollectionName = "cuentas_eliminadas";
    private const string _deletedField = "eliminadaEn";
    private const string _erasedField = "borradaEn";
    private const string _attemptField = "intentadaEn";
    private const string _pseudonymField = "seudonimo";

    private static readonly FilterDefinitionBuilder<BsonDocument> _filter = Builders<BsonDocument>.Filter;

    private IMongoCollection<BsonDocument> Accounts => database.GetCollection<BsonDocument>(CollectionName);

    public Task RegisterAsync(string sub, DateTime now, CancellationToken cancellationToken) =>
        Accounts.UpdateOneAsync(
            _filter.Eq("_id", sub),
            Builders<BsonDocument>.Update.SetOnInsert(_deletedField, now).SetOnInsert(_erasedField, BsonNull.Value).SetOnInsert(_attemptField, now),
            new UpdateOptions { IsUpsert = true },
            cancellationToken);

    public async Task<IReadOnlyList<DeletedAccount>> PendingErasureAsync(int limit, CancellationToken cancellationToken)
    {
        var found = await Accounts.Find(_filter.Eq(_erasedField, BsonNull.Value))
            .Sort(Builders<BsonDocument>.Sort.Ascending(_attemptField)).Limit(limit).ToListAsync(cancellationToken);
        return [.. found.Select(Read)];
    }

    public async Task<IReadOnlyList<DeletedAccount>> DueForDissociationAsync(DateTime deletedBefore, int limit, CancellationToken cancellationToken)
    {
        var found = await Accounts.Find(_filter.Lte(_deletedField, deletedBefore) & _filter.Type(_erasedField, BsonType.DateTime))
            .Sort(Builders<BsonDocument>.Sort.Ascending(_attemptField)).Limit(limit).ToListAsync(cancellationToken);
        return [.. found.Select(Read)];
    }

    public Task MarkAttemptAsync(string sub, DateTime now, CancellationToken cancellationToken) => SetAsync(sub, _attemptField, now, cancellationToken);

    public Task MarkErasedAsync(string sub, DateTime now, CancellationToken cancellationToken) => SetAsync(sub, _erasedField, now, cancellationToken);

    public async Task<string> PseudonymAsync(string sub, string candidate, CancellationToken cancellationToken)
    {
        await Accounts.UpdateOneAsync(
            _filter.Eq("_id", sub) & _filter.Exists(_pseudonymField, false),
            Builders<BsonDocument>.Update.Set(_pseudonymField, candidate),
            cancellationToken: cancellationToken);
        var document = await Accounts.Find(_filter.Eq("_id", sub)).SingleAsync(cancellationToken);
        return document[_pseudonymField].AsString;
    }

    public Task ForgetAsync(string sub, CancellationToken cancellationToken) => Accounts.DeleteOneAsync(_filter.Eq("_id", sub), cancellationToken);

    private async Task SetAsync(string sub, string field, DateTime now, CancellationToken cancellationToken) =>
        await Accounts.UpdateOneAsync(_filter.Eq("_id", sub), Builders<BsonDocument>.Update.Set(field, now), cancellationToken: cancellationToken);

    private static DeletedAccount Read(BsonDocument d) => new(
        d["_id"].AsString,
        d[_deletedField].ToUniversalTime(),
        d.TryGetValue(_erasedField, out var erased) && erased.IsValidDateTime ? erased.ToUniversalTime() : null,
        d.TryGetValue(_pseudonymField, out var pseudonym) && pseudonym.IsString ? pseudonym.AsString : null);
}
