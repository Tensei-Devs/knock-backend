extern alias IdentityApi;

using System.Diagnostics.Metrics;
using System.Net;
using System.Security.Cryptography;
using AwesomeAssertions;
using IdentityApi::Knock.Identity.Api.Hosting.Procesos.Outbox;
using IdentityApi::Knock.Identity.Api.Hosting.Procesos.TareasProgramadas;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Data;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Domain;
using IdentityApi::Knock.Identity.Api.Modules.Trust.Services;
using Knock.Hosting.Procesos;
using Knock.IntegrationTest.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Identity;

/// <summary>
/// Spec 054, enmienda 2026-11-29 (eventos sin destino), parte de Identidad: <c>VerificacionSinRevisarAlertada</c> y <c>FotosDeVerificacionBorradas</c> se escriben ya en
/// <c>sin_destino</c>, el procesador no los toca y nunca terminan <c>fallido</c>. MongoDB real (Testcontainers), reloj simulado y solo datos ficticios.
/// </summary>
public sealed class Spec054SinDestinoTests
{
    private static readonly DateTime _now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
    private static readonly string _key = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)(i + 7)).ToArray());

    [Fact]
    public async Task Each_No_Destination_Type_Is_Written_Terminal_In_The_Same_Transaction_And_Not_On_Abort_CA_054_26()
    {
        await using var world = await World.StartAsync();
        var changes = world.Database.GetCollection<BsonDocument>("cambios");
        await changes.Database.CreateCollectionAsync("cambios");
        var store = new OutboxStore(world.Database);
        var measured = new List<(string Proceso, string Tipo, int Tags)>();
        using var listener = Listen(measured);

        foreach (var type in OutboxReglas.TiposSinDestino)
        {
            var aborted = Event(type);
            await WriteAsync(world.Client, changes, store, aborted, commit: false);
            (await world.Outbox.CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq("_id", aborted.Id))).Should().Be(0, "si la transacción falla no queda evento (R-02)");

            var committed = Event(type);
            await WriteAsync(world.Client, changes, store, committed, commit: true);

            var stored = await world.Outbox.Find(Builders<BsonDocument>.Filter.Eq("_id", committed.Id)).SingleAsync();
            stored["estado"].AsString.Should().Be(ProcesosMetrics.SinDestino);
            stored["tipo"].AsString.Should().Be(type);
            stored["intentos"].ToInt32().Should().Be(0);
            stored["creadoEn"].ToUniversalTime().Should().Be(_now);
            stored["actualizadoEn"].ToUniversalTime().Should().Be(_now);
            stored["limpiarEn"].ToUniversalTime().Should().Be(_now.AddDays(14), "limpiarEn = creadoEn + 14 días");
            stored.Contains("programadaPara").Should().BeFalse("sin programadaPara la reserva no lo ve");
            stored.Contains("reservadaHasta").Should().BeFalse();
            stored.Contains("reservaId").Should().BeFalse();
            (await changes.CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq("_id", committed.Id))).Should().Be(1, "el cambio de negocio y el evento se confirman juntos");
        }

        measured.Should().Contain(("outbox", "VerificacionSinRevisarAlertada", 2)).And.Contain(("outbox", "FotosDeVerificacionBorradas", 2), "suma 1 al escribir, solo con proceso y tipo");
    }

    [Fact]
    public async Task The_Processor_Delivers_Only_The_Pending_Event_With_Delivery_And_Leaves_No_Destination_Events_Untouched_CA_054_28()
    {
        await using var world = await World.StartAsync();
        var store = new OutboxStore(world.Database);
        var noDestination = OutboxReglas.TiposSinDestino.Select(Event).ToList();
        var revokedSid = Guid.NewGuid().ToString("N");
        var revoked = new EventoDeOutbox(OutboxReglas.BuildId("sesion_revocada", revokedSid, 1), "sesion_revocada", "messaging", new BsonDocument { ["eventoId"] = "e", ["sid"] = revokedSid });
        using (var session = await world.Client.StartSessionAsync())
        {
            foreach (var evento in noDestination.Append(revoked))
            {
                (await store.AddAsync(session, evento, _now.AddMinutes(-30), CancellationToken.None)).Should().BeTrue();
            }
        }

        var before = await SnapshotAsync(world.Outbox, noDestination);
        using var handler = new RecordingHandler();
        var clock = new MovingClock(_now);
        var processor = new ProcesadorDeOutbox(store, Delivery(handler, clock), clock, NullLogger<ProcesadorDeOutbox>.Instance);

        var processed = 0;
        for (var step = 0; step < 6; step++)
        {
            while (await processor.ProcessOneAsync(CancellationToken.None))
            {
                processed++;
            }

            clock.Advance(TimeSpan.FromHours(1));
        }

        processed.Should().Be(1, "solo el pendiente con entrega se reserva");
        handler.Bodies.Should().ContainSingle().Which.Should().Contain(revokedSid);
        handler.Bodies.Should().NotContain(body => body.Contains("verificacionId", StringComparison.Ordinal), "un evento sin destino no genera llamada HTTP");
        (await world.Outbox.Find(Builders<BsonDocument>.Filter.Eq("_id", revoked.Id)).SingleAsync())["estado"].AsString.Should().Be("entregado");
        (await SnapshotAsync(world.Outbox, noDestination)).Should().Equal(before, "los sin_destino conservan su documento: sin reserva ni intento");
    }

    [Fact]
    public async Task Alert_Marks_Once_And_Purge_Deletes_Photos_And_Both_Events_Stay_No_Destination_Never_Failed_CA_054_30()
    {
        await using var world = await World.StartAsync();
        var outbox = new OutboxStore(world.Database);
        var purgeStore = new VerificationPurgeStore(world.Database, outbox);
        var clock = new MovingClock(_now);
        var underReview = await SeedVerificationAsync(world, _now.AddHours(-25));
        var expired = await SeedVerificationAsync(world, _now.AddDays(-7).AddMinutes(-1));
        var alert = new AvisarAlVerificadorHandler(purgeStore, clock);

        await alert.HandleAsync(Reserved(PurgeEvents.AlertTask, underReview), CancellationToken.None);
        var firstMark = (await VerificationAsync(world, underReview))["alertadaEn"].ToUniversalTime();
        clock.Advance(TimeSpan.FromHours(1));
        await alert.HandleAsync(Reserved(PurgeEvents.AlertTask, underReview), CancellationToken.None);
        var purged = await purgeStore.PurgeAsync(expired, PurgeReasons.Expired, clock.GetUtcNow().UtcDateTime, _ => Task.CompletedTask, CancellationToken.None);

        firstMark.Should().Be(_now);
        (await VerificationAsync(world, underReview))["alertadaEn"].ToUniversalTime().Should().Be(firstMark, "alertadaEn se marca una sola vez");
        purged.Should().Be(PurgeOutcome.Purged);
        var deleted = await VerificationAsync(world, expired);
        deleted["estado"].AsString.Should().Be(VerificationStates.NotVerified);
        deleted["llaveEnvuelta"].IsBsonNull.Should().BeTrue("la llave se destruye como hasta ahora");
        deleted["fotos"].AsBsonArray.Select(photo => photo["estado"].AsString).Should().AllBe(PhotoStates.Deleted);
        deleted["fotos"].AsBsonArray.Select(photo => photo["blob"]).Should().AllSatisfy(blob => blob.IsBsonNull.Should().BeTrue());

        var processor = new ProcesadorDeOutbox(outbox, new EntregaInternaNoDisponible(), clock, NullLogger<ProcesadorDeOutbox>.Instance);
        for (var step = 0; step < 10; step++)
        {
            clock.Advance(TimeSpan.FromHours(1));
            (await processor.ProcessOneAsync(CancellationToken.None)).Should().BeFalse("el procesador no reserva ni reintenta un sin_destino");
        }

        var events = await world.Outbox.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
        events.Select(e => e["_id"].AsString).Should().BeEquivalentTo(
            OutboxReglas.BuildId(PurgeEvents.UnreviewedAlert, underReview.ToString(), 1),
            OutboxReglas.BuildId(PurgeEvents.PhotosDeleted, expired.ToString(), 1));
        events.Should().AllSatisfy(e =>
        {
            e["estado"].AsString.Should().Be(ProcesosMetrics.SinDestino, "nunca fallido");
            e["intentos"].ToInt32().Should().Be(0);
        });
    }

    private static EventoDeOutbox Event(string type)
    {
        var id = ObjectId.GenerateNewId().ToString();
        return new EventoDeOutbox(OutboxReglas.BuildId(type, id, 1), type, type == PurgeEvents.UnreviewedAlert ? "identity" : "messaging", new BsonDocument { ["verificacionId"] = id });
    }

    private static async Task WriteAsync(MongoClient client, IMongoCollection<BsonDocument> changes, OutboxStore store, EventoDeOutbox evento, bool commit)
    {
        using var session = await client.StartSessionAsync();
        session.StartTransaction();
        await changes.InsertOneAsync(session, new BsonDocument("_id", evento.Id));
        await store.AddAsync(session, evento, _now, CancellationToken.None);
        await (commit ? session.CommitTransactionAsync() : session.AbortTransactionAsync());
    }

    private static MeterListener Listen(List<(string Proceso, string Tipo, int Tags)> measured)
    {
        var listener = new MeterListener
        {
            InstrumentPublished = (instrument, l) =>
            {
                if (instrument.Meter.Name == ProcesosMetrics.MeterName && instrument.Name == ProcesosMetrics.NoDestinationInstrument)
                {
                    l.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            string? proceso = null, tipo = null;
            foreach (var tag in tags)
            {
                proceso = tag.Key == "proceso" ? tag.Value as string : proceso;
                tipo = tag.Key == "tipo" ? tag.Value as string : tipo;
            }

            lock (measured)
            {
                measured.Add((proceso ?? string.Empty, tipo ?? string.Empty, value == 1 ? tags.Length : -1));
            }
        });
        listener.Start();
        return listener;
    }

    private static async Task<List<string>> SnapshotAsync(IMongoCollection<BsonDocument> outbox, IEnumerable<EventoDeOutbox> events)
    {
        var ids = events.Select(e => e.Id).ToList();
        var documents = await outbox.Find(Builders<BsonDocument>.Filter.In("_id", ids)).Sort(Builders<BsonDocument>.Sort.Ascending("_id")).ToListAsync();
        documents.Should().HaveCount(ids.Count);
        return [.. documents.Select(document => document.ToJson())];
    }

    private static async Task<ObjectId> SeedVerificationAsync(World world, DateTime sentAt)
    {
        var id = ObjectId.GenerateNewId();
        await world.Database.GetCollection<BsonDocument>(VerificationStore.VerificationsCollection).InsertOneAsync(new BsonDocument
        {
            ["_id"] = id,
            ["usuarioId"] = "persona-ficticia-" + id,
            ["estado"] = VerificationStates.UnderReview,
            ["enviadoEn"] = sentAt,
            ["alertadaEn"] = BsonNull.Value,
            ["purgadaEn"] = BsonNull.Value,
            ["llaveEnvuelta"] = new BsonBinaryData(new byte[] { 1, 2, 3 }),
            ["fotos"] = new BsonArray
            {
                new BsonDocument { ["tipo"] = "frente", ["estado"] = "confirmada", ["blob"] = "blob-ficticio-1" },
                new BsonDocument { ["tipo"] = "selfie", ["estado"] = "confirmada", ["blob"] = "blob-ficticio-2" },
            },
        });
        return id;
    }

    private static Task<BsonDocument> VerificationAsync(World world, ObjectId id) =>
        world.Database.GetCollection<BsonDocument>(VerificationStore.VerificationsCollection).Find(Builders<BsonDocument>.Filter.Eq("_id", id)).SingleAsync();

    private static TareaReservada Reserved(string type, ObjectId id) => new(ObjectId.GenerateNewId(), type, id.ToString(), "reserva-ficticia", 0);

    private static EntregaInternaHttp Delivery(RecordingHandler handler, TimeProvider clock) =>
        new(new SingleClientFactory(handler), Options.Create(new EntregaInternaOptions
        {
            Market = new DestinoInterno { BaseUrl = "http://market.invalid", InternalKey = _key },
            Messaging = new DestinoInterno { BaseUrl = "http://messaging.invalid", InternalKey = _key },
        }), clock);

    private sealed class World : IAsyncDisposable
    {
        private World(MongoClient client, IMongoDatabase database)
        {
            Client = client;
            Database = database;
        }

        public MongoClient Client { get; }

        public IMongoDatabase Database { get; }

        public IMongoCollection<BsonDocument> Outbox => Database.GetCollection<BsonDocument>("outbox");

        public static async Task<World> StartAsync()
        {
            var fixture = await DocumentDbFixture.SharedAsync();
            var client = new MongoClient(fixture.ConnectionString);
            var database = client.GetDatabase("s054_sd_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6)));
            await database.CreateCollectionAsync("outbox");
            await database.CreateCollectionAsync(VerificationStore.VerificationsCollection);
            return new World(client, database);
        }

        public async ValueTask DisposeAsync()
        {
            await Client.DropDatabaseAsync(Database.DatabaseNamespace.DatabaseName);
            Client.Dispose();
        }
    }

    private sealed class MovingClock(DateTime start) : TimeProvider
    {
        private DateTimeOffset _current = new(start, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _current;

        public void Advance(TimeSpan by) => _current += by;
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
    }
}
