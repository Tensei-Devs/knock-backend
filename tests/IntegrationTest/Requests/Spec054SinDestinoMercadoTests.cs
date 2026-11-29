extern alias MarketApi;

using System.Net;
using System.Security.Cryptography;
using AwesomeAssertions;
using Knock.Hosting.Data;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Modules.Requests.Data;
using MarketApi::Knock.Market.Api.Modules.Requests.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;
using Bandeja = MarketApi::Knock.Market.Api.Common.Bandeja;

namespace Knock.IntegrationTest.Requests;

/// <summary>
/// Spec 054, enmienda 2026-11-29 (Mercado): un evento sin entrega se escribe ya <c>sin_destino</c> en la misma transacción (CA-26) y el despachador nunca lo toma (CA-28). MongoDB real
/// (documentdb-local con Testcontainers) y reloj de prueba; solo datos ficticios.
/// </summary>
public sealed class Spec054SinDestinoMercadoTests
{
    private static readonly string _marketKeyBase64 = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static readonly DateTime _created = new(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc);

    public static TheoryData<string> SinDestino() => [.. Bandeja.DocumentoDeBandeja.TiposSinDestino];

    [Theory]
    [MemberData(nameof(SinDestino))]
    public async Task Cada_Tipo_De_La_Lista_Se_Confirma_Sin_Destino_Con_El_Mismo_Id_CA_054_26(string tipo)
    {
        await using var scope = await DatabaseScope.StartAsync();
        var aggregate = ObjectId.GenerateNewId().ToString();
        var message = OutboxMessage.CreateVersion(tipo, aggregate, 1, new BsonDocument("visitaId", aggregate), _created);

        using (var session = await scope.Database.Client.StartSessionAsync())
        {
            await session.WithTransactionAsync(async (transaction, token) =>
            {
                await new MongoOutbox(scope.Database).AddAsync(transaction, message, token);
                return true;
            });
        }

        var stored = await scope.Outbox.Find(Builders<BsonDocument>.Filter.Eq("_id", message.Id)).SingleAsync();
        AssertSinDestino(stored, message.Id, tipo, _created);
    }

    [Fact]
    public async Task Si_La_Transaccion_Falla_No_Queda_Evento_Sin_Destino_CA_054_26()
    {
        await using var scope = await DatabaseScope.StartAsync();
        var message = OutboxMessage.Create("VisitaCerrada", ObjectId.GenerateNewId().ToString(), [], _created);

        using (var session = await scope.Database.Client.StartSessionAsync())
        {
            var write = () => session.WithTransactionAsync<bool>(async (transaction, token) =>
            {
                await new MongoOutbox(scope.Database).AddAsync(transaction, message, token);
                throw new InvalidOperationException("falla después de escribir el evento");
            });
            await write.Should().ThrowAsync<InvalidOperationException>();
        }

        (await scope.Outbox.CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq("_id", message.Id))).Should().Be(0, "R-02: sin transacción confirmada no hay evento");
    }

    [Fact]
    public async Task Los_Flujos_Reales_Escriben_Sin_Destino_Y_Lo_Que_Tiene_Entrega_Sigue_Pendiente_CA_054_26()
    {
        await using var host = await Spec020Host.StartAsync();
        var visit = await host.ConfirmedVisitAsync();
        var store = new VisitStore(host.Database, Options.Create(new KnockMongoOptions()), new MongoOutbox(host.Database));
        var record = (await store.FindAsync(visit.VisitId, CancellationToken.None))!;
        (await store.CloseAsync(record, VisitCloseReason.Cancelled, DateTime.UtcNow, CancellationToken.None)).Should().BeTrue();
        await host.SetVisitAsync(visit.VisitId, Builders<BsonDocument>.Update.Set("estado", "terminada").Set("terminadaEn", DateTime.UtcNow.AddDays(-1)));
        await host.Database.GetCollection<BsonDocument>("solicitudes").UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", visit.RequestId), Builders<BsonDocument>.Update.Set("estado", "terminada"));
        using var review = await host.SendAsync(HttpMethod.Post, $"/api/v1/visitas/{visit.VisitId}/opinion", host.ClientSub, new { calificacion = 5 });
        review.StatusCode.Should().Be(HttpStatusCode.Created);
        var reviewId = (await Spec020Host.ReadAsync(review)).GetProperty("id").GetString();
        using var answer = await host.SendAsync(HttpMethod.Post, $"/api/v1/opiniones/{reviewId}/respuesta", visit.Technician.Sub, new { texto = "Gracias por confiar" });
        answer.StatusCode.Should().Be(HttpStatusCode.OK);

        var outbox = host.Database.GetCollection<BsonDocument>("outbox");
        foreach (var tipo in new[] { "SolicitudCreada", "VisitaConfirmada", "VisitaCerrada", "OpinionCreada", "OpinionRespondida" })
        {
            var stored = await outbox.Find(Builders<BsonDocument>.Filter.Eq("tipo", tipo)).SingleAsync();
            AssertSinDestino(stored, stored["_id"].AsString, tipo, stored["creadoEn"].ToUniversalTime());
        }

        foreach (var tipo in new[] { "CotizacionElegida", "CotizacionAceptada" })
        {
            var stored = await outbox.Find(Builders<BsonDocument>.Filter.Eq("tipo", tipo)).SingleAsync();
            stored["estado"].AsString.Should().Be("pendiente", $"{tipo} tiene entrega registrada");
            stored.Names.Should().NotContain("limpiarEn");
        }
    }

    [Fact]
    public async Task El_Despachador_Solo_Entrega_El_Pendiente_Con_Entrega_Y_No_Toca_Los_Sin_Destino_CA_054_28()
    {
        await using var scope = await DatabaseScope.StartAsync();
        var clock = new Spec053DespachadorBandejaTests.TestClock();
        var created = clock.GetUtcNow().UtcDateTime;
        var sinDestino = Bandeja.DocumentoDeBandeja.TiposSinDestino
            .Select(tipo => Bandeja.DocumentoDeBandeja.Nuevo($"{tipo}:{ObjectId.GenerateNewId()}", tipo, "agregado", new BsonDocument("visitaId", "v"), created.AddMinutes(-30)))
            .ToList();
        var visitId = ObjectId.GenerateNewId().ToString();
        var pendingId = $"{Bandeja.EntregaReporteNoTerminado.EventType}:{visitId}";
        await scope.Outbox.InsertManyAsync([.. sinDestino, Bandeja.DocumentoDeBandeja.Nuevo(pendingId, Bandeja.EntregaReporteNoTerminado.EventType, visitId, new BsonDocument { ["visitaId"] = visitId, ["clienteId"] = "cliente-ficticio", ["tecnicoUsuarioId"] = "tecnico-ficticio" }, created)]);
        var before = await scope.Outbox.Find(Builders<BsonDocument>.Filter.Eq("estado", "sin_destino")).SortBy(x => x["_id"]).ToListAsync();
        using var handler = new Spec053DespachadorBandejaTests.CaptureHandler(HttpStatusCode.Accepted);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [Bandeja.EntregaReporteNoTerminado.BaseUrlConfigurationKey] = "http://identity.test",
            [Bandeja.EntregaReporteNoTerminado.KeyConfigurationKey] = _marketKeyBase64,
        }).Build();
        var delivery = new Bandeja.EntregaReporteNoTerminado(new HandlerFactory(handler), configuration, Options.Create(new Bandeja.BandejaOptions()), clock);
        var store = new BandejaStore(scope.Database);
        var dispatcher = new Bandeja.DespachadorDeBandeja(store, [delivery], clock, NullLogger<Bandeja.DespachadorDeBandeja>.Instance);

        (await dispatcher.DispatchOneAsync(CancellationToken.None)).Should().BeTrue();
        (await dispatcher.DispatchOneAsync(CancellationToken.None)).Should().BeFalse("solo había un evento con entrega");
        (await store.ReserveAsync(created.AddDays(1), [.. Bandeja.DocumentoDeBandeja.TiposSinDestino], CancellationToken.None)).Should().BeNull(
            "aunque se pidieran sus tipos, la reserva solo lee pendiente o en_proceso vencido");

        handler.Requests.Should().ContainSingle().Which.Body.Should().Contain(visitId);
        (await scope.Outbox.Find(Builders<BsonDocument>.Filter.Eq("_id", pendingId)).SingleAsync())["estado"].AsString.Should().Be("entregado");
        var after = await scope.Outbox.Find(Builders<BsonDocument>.Filter.Eq("estado", "sin_destino")).SortBy(x => x["_id"]).ToListAsync();
        after.Should().BeEquivalentTo(before, options => options.WithStrictOrdering(), "sin reserva, sin intento y sin cambio en el documento");
    }

    private static void AssertSinDestino(BsonDocument stored, string id, string tipo, DateTime created)
    {
        stored["_id"].AsString.Should().Be(id);
        stored["tipo"].AsString.Should().Be(tipo);
        stored["estado"].AsString.Should().Be("sin_destino", $"{tipo} no tiene entrega registrada");
        stored["intentos"].AsInt32.Should().Be(0);
        stored["actualizadoEn"].ToUniversalTime().Should().Be(created);
        stored["limpiarEn"].ToUniversalTime().Should().Be(created.AddDays(14));
        stored.Names.Should().NotContain(["programadaPara", "reservadaHasta", "reservaId"]);
    }

    private sealed class HandlerFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class DatabaseScope : IAsyncDisposable
    {
        private readonly MongoClient _client;
        private readonly string _name = "s054_sd_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6));

        private DatabaseScope(string connection)
        {
            _client = new MongoClient(connection);
            Database = _client.GetDatabase(_name);
        }

        public IMongoDatabase Database { get; }

        public IMongoCollection<BsonDocument> Outbox => Database.GetCollection<BsonDocument>("outbox");

        public static async Task<DatabaseScope> StartAsync()
        {
            var scope = new DatabaseScope((await DocumentDbFixture.SharedAsync()).ConnectionString);
            await scope.Database.CreateCollectionAsync("outbox");
            return scope;
        }

        public async ValueTask DisposeAsync()
        {
            await _client.DropDatabaseAsync(_name);
            _client.Dispose();
        }
    }
}
