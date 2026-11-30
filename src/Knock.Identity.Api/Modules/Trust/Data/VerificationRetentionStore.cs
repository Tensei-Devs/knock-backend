using Knock.Hosting.Data;
using Knock.Identity.Api.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Knock.Identity.Api.Modules.Trust.Data;

/// <summary>
/// Plazo de conservación de lo que queda de la verificación de una cuenta eliminada (spec 025, enmienda del 2026-11-29): el resultado, las fechas, el consentimiento y la huella de la CURP
/// llevan <c>conservarHasta</c> y un índice TTL los borra. La huella se conserva ese tiempo para que la CURP no vuelva a usarse en otra cuenta mientras tanto (antifraude). Idempotente:
/// no mueve una fecha ya puesta. Nunca lee ni devuelve CURP, huella ni llaves.
/// </summary>
internal sealed class VerificationRetentionStore([FromKeyedServices(DataExtensions.DatabaseKey)] IMongoDatabase database)
{
    /// <summary>Días que se conserva la huella de la CURP y el registro de verificación tras eliminar la cuenta.</summary>
    public const int RetentionDays = 365;

    public const string RetainUntilField = "conservarHasta";

    private static readonly FilterDefinitionBuilder<BsonDocument> _filter = Builders<BsonDocument>.Filter;

    public async Task ScheduleAsync(string sub, DateTime now, CancellationToken cancellationToken)
    {
        var until = now.AddDays(RetentionDays);
        var pending = _filter.Eq("usuarioId", sub) & _filter.Exists(RetainUntilField, false);
        var set = Builders<BsonDocument>.Update.Set(RetainUntilField, until);
        await database.GetCollection<BsonDocument>(VerificationStore.VerificationsCollection).UpdateManyAsync(pending, set, cancellationToken: cancellationToken);
        await database.GetCollection<BsonDocument>(VerificationStore.ConsentsCollection).UpdateManyAsync(pending, set, cancellationToken: cancellationToken);
    }
}
