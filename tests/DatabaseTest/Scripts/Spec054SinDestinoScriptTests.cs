extern alias identity;

using System.Security.Cryptography;
using AwesomeAssertions;
using identity::Knock.Identity.Api.Hosting.Procesos.Outbox;
using Knock.DatabaseTest.Support;
using Knock.IntegrationTest.Support;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.DatabaseTest.Scripts;

/// <summary>
/// Spec 054, enmienda 2026-11-29 (T-13, CA-31): <c>db/054-z-outbox-sin-destino.js</c> mueve a <c>sin_destino</c> solo los eventos acumulados de los tipos de las listas en sus
/// estados de origen, es idempotente y sin <c>KNOCK_CONFIRMAR=si</c> no escribe. El índice TTL sobre <c>limpiarEn</c> alcanza lo movido a los 14 días (como en la prueba de la
/// spec 013) y borra de verdad un <c>sin_destino</c> ya vencido (se espera al monitor TTL de la base, hasta tres minutos). Solo datos ficticios.
/// </summary>
public sealed class Spec054SinDestinoScriptTests
{
    private const string _script = MongoToolsContainer.DbDirectory + "/054-z-outbox-sin-destino.js";
    private const string _expiredId = "FotosDeVerificacionBorradas:vencido:1";

    private static readonly string[] _marketTypes =
    [
        "SolicitudCreada", "CotizacionRechazada", "CotizacionRetirada", "VisitaConfirmada", "VisitaEnCurso", "VisitaBloqueada", "VisitaCerrada",
        "AvisoConfianzaPreparado", "PermisoFotosCambiado", "OpinionCreada", "OpinionRespondida", "PeriodoDeOpinionCerrado",
    ];

    [Fact]
    public async Task Moves_Only_The_Origin_Events_Is_Idempotent_And_Writes_Nothing_Without_Confirmation_CA_054_31()
    {
        var documentDb = await DocumentDbFixture.SharedAsync();
        var suffix = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6));
        var (marketName, identityName) = ("s054z_market_" + suffix, "s054z_identity_" + suffix);
        using var client = new MongoClient(documentDb.ConnectionString);
        try
        {
            await using var tools = await MongoToolsContainer.StartAsync(documentDb, new Dictionary<string, string>
            {
                ["KNOCK_DB_MARKET"] = marketName,
                ["KNOCK_DB_IDENTITY"] = identityName,
                ["KNOCK_DB_MESSAGING"] = "s054z_messaging_" + suffix,
            });
            var indexes = await tools.RunAsync("mongosh", "--nodb", "--quiet", "--file", MongoToolsContainer.DbDirectory + "/054-outbox-y-tareas-programadas.js");
            indexes.ExitCode.Should().Be(0, indexes.Output);
            var market = client.GetDatabase(marketName).GetCollection<BsonDocument>("outbox");
            var identityOutbox = client.GetDatabase(identityName).GetCollection<BsonDocument>("outbox");
            var past = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
            var oldQuote = ObjectId.GenerateNewId();
            var moveMarket = new List<BsonValue>();
            var moveIdentity = new List<BsonValue>();
            var marketSeed = new List<BsonDocument>();
            foreach (var (type, i) in _marketTypes.Select((type, i) => (type, i)))
            {
                var state = i % 2 == 0 ? "pendiente" : "en_proceso";
                marketSeed.Add(Item($"{type}:m{i}:1", type, state, past, intentos: i % 3, reserved: state == "en_proceso"));
                moveMarket.Add($"{type}:m{i}:1");
            }

            marketSeed.Add(new BsonDocument { ["_id"] = oldQuote, ["tipo"] = "CotizacionEnviada", ["estado"] = "pendiente", ["intentos"] = 0, ["creadoEn"] = past, ["actualizadoEn"] = past });
            moveMarket.Add(oldQuote);
            marketSeed.Add(Item("CotizacionEnviada:nueva:1", "CotizacionEnviada", "pendiente", past));
            marketSeed.Add(Item("OpinionCreada:fallido:1", "OpinionCreada", "fallido", past, intentos: 5));
            marketSeed.Add(Item("VisitaCerrada:entregado:1", "VisitaCerrada", "entregado", past));
            marketSeed.Add(Item("TipoConEntregaFicticio:1:1", "TipoConEntregaFicticio", "pendiente", past));
            await market.InsertManyAsync(marketSeed);

            var identitySeed = new List<BsonDocument>();
            foreach (var type in OutboxReglas.TiposSinDestino)
            {
                foreach (var state in new[] { "pendiente", "en_proceso", "fallido" })
                {
                    identitySeed.Add(Item($"{type}:{state}:1", type, state, past, intentos: state == "fallido" ? 5 : 1, reserved: state == "en_proceso"));
                    moveIdentity.Add($"{type}:{state}:1");
                }

                identitySeed.Add(Item($"{type}:entregado:1", type, "entregado", past));
            }

            identitySeed.Add(Item("sesion_revocada:fallido:1", "sesion_revocada", "fallido", past, intentos: 5));
            identitySeed.Add(Item("sesion_revocada:pendiente:1", "sesion_revocada", "pendiente", past));
            await identityOutbox.InsertManyAsync(identitySeed);

            // Un sin_destino con limpiarEn vencido: el proceso TTL real de la base lo borra cuando pasa (cada ~60 s), así que queda fuera de las fotografías.
            var expired = Item(_expiredId, "FotosDeVerificacionBorradas", "sin_destino", past);
            expired["limpiarEn"] = past.AddDays(14);
            await identityOutbox.InsertOneAsync(expired);
            var original = await SnapshotAsync(market, identityOutbox);

            var rehearsal = await tools.RunAsync("sh", "-c", $"env -u KNOCK_CONFIRMAR mongosh --nodb --quiet --file {_script}");

            rehearsal.ExitCode.Should().Be(0, rehearsal.Output);
            rehearsal.Output.Should().Contain("Movería: market SolicitudCreada 1").And.Contain("Movería: market CotizacionEnviada 1")
                .And.Contain("Movería: identity FotosDeVerificacionBorradas 3").And.Contain($"Total que movería: {moveMarket.Count + moveIdentity.Count}");
            (await SnapshotAsync(market, identityOutbox)).Should().Equal(original, "sin KNOCK_CONFIRMAR=si no se modifica nada");

            var before = DateTime.UtcNow.AddSeconds(-5);
            var first = await tools.RunAsync("sh", "-c", $"KNOCK_CONFIRMAR=si mongosh --nodb --quiet --file {_script}");
            var after = DateTime.UtcNow.AddSeconds(5);

            first.ExitCode.Should().Be(0, first.Output);
            first.Output.Should().Contain($"Total movido: {moveMarket.Count + moveIdentity.Count}");
            await AssertMovedAsync(market, marketSeed, moveMarket, before, after);
            await AssertMovedAsync(identityOutbox, identitySeed, moveIdentity, before, after);
            var moved = await SnapshotAsync(market, identityOutbox);

            var second = await tools.RunAsync("sh", "-c", $"KNOCK_CONFIRMAR=si mongosh --nodb --quiet --file {_script}");

            second.ExitCode.Should().Be(0, second.Output);
            second.Output.Should().Contain("Total movido: 0");
            (await SnapshotAsync(market, identityOutbox)).Should().Equal(moved, "una segunda corrida no modifica nada");

            (await MongoIndexes.DescribeAsync(client.GetDatabase(identityName), "outbox")).Should().Contain("limpiarEn_1 limpiarEn:1 - ttl:0");
            (await ReachedByTtlAsync(identityOutbox, DateTime.UtcNow)).Should().BeSubsetOf([_expiredId], "solo el vencido está al alcance del TTL hoy");
            (await ReachedByTtlAsync(identityOutbox, after.AddDays(14))).Should().Contain(moveIdentity.Select(id => id.AsString), "el TTL los borra a los 14 días");
            (await WaitUntilGoneAsync(identityOutbox, _expiredId)).Should().BeTrue("el índice TTL sobre limpiarEn borra un sin_destino vencido");
        }
        finally
        {
            await client.DropDatabaseAsync(marketName);
            await client.DropDatabaseAsync(identityName);
        }
    }

    private static BsonDocument Item(string id, string type, string state, DateTime at, int intentos = 0, bool reserved = false)
    {
        var document = new BsonDocument
        {
            ["_id"] = id,
            ["tipo"] = type,
            ["estado"] = state,
            ["intentos"] = intentos,
            ["datos"] = new BsonDocument { ["recursoId"] = "recurso-ficticio-" + id.Length },
            ["creadoEn"] = at,
            ["actualizadoEn"] = at,
            ["programadaPara"] = at,
        };
        if (reserved)
        {
            document["reservadaHasta"] = at.AddMinutes(2);
            document["reservaId"] = "reserva-ficticia";
        }

        return document;
    }

    private static async Task AssertMovedAsync(IMongoCollection<BsonDocument> outbox, List<BsonDocument> seed, List<BsonValue> moveIds, DateTime before, DateTime after)
    {
        foreach (var original in seed)
        {
            var current = await outbox.Find(Builders<BsonDocument>.Filter.Eq("_id", original["_id"])).SingleAsync();
            if (!moveIds.Contains(original["_id"]))
            {
                current.ToJson().Should().Be(original.ToJson(), "los demás no cambian");
                continue;
            }

            current["estado"].AsString.Should().Be("sin_destino");
            current["estadoAnterior"].AsString.Should().Be(original["estado"].AsString);
            current["limpiarEn"].ToUniversalTime().Should().BeOnOrAfter(before.AddDays(14)).And.BeOnOrBefore(after.AddDays(14));
            current["actualizadoEn"].ToUniversalTime().Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
            current.Contains("reservadaHasta").Should().BeFalse();
            current.Contains("reservaId").Should().BeFalse();
            current["intentos"].Should().Be(original["intentos"], "no toca intentos");
            current.GetValue("datos", BsonNull.Value).Should().Be(original.GetValue("datos", BsonNull.Value), "no toca datos");
        }
    }

    private static async Task<List<string>> SnapshotAsync(params IMongoCollection<BsonDocument>[] collections)
    {
        var all = new List<string>();
        foreach (var collection in collections)
        {
            var documents = await collection.Find(Builders<BsonDocument>.Filter.Ne("_id", _expiredId)).ToListAsync();
            all.AddRange(documents.Select(document => document.ToJson()).Order(StringComparer.Ordinal));
        }

        return all;
    }

    private static async Task<bool> WaitUntilGoneAsync(IMongoCollection<BsonDocument> outbox, string id)
    {
        // El monitor TTL de MongoDB corre cada 60 s; se espera hasta tres pasadas.
        for (var attempt = 0; attempt < 36; attempt++)
        {
            if (await outbox.CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq("_id", id)) == 0)
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromSeconds(5));
        }

        return false;
    }

    private static async Task<List<string>> ReachedByTtlAsync(IMongoCollection<BsonDocument> outbox, DateTime instant)
    {
        var documents = await outbox.Find(Builders<BsonDocument>.Filter.Lte("limpiarEn", instant)).ToListAsync();
        return [.. documents.Select(document => document["_id"].AsString)];
    }
}
