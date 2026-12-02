extern alias MarketApi;

using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Modules.Requests.Services;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace Knock.IntegrationTest.Requests;

/// <summary>
/// Enmiendas del 2026-11-29 (specs 020, 024 y 051): al consumir <c>CuentaEliminada</c> se borran los datos sin motivo para conservarse y, cumplido el plazo, el barrido disocia el
/// historial. MongoDB real; solo datos ficticios.
/// </summary>
public sealed class Spec020CuentaEliminadaTests
{
    /// <summary>Todos los módulos en la misma base propia de la prueba, como en la nube.</summary>
    private static Dictionary<string, string?> Settings()
    {
        var database = "market_del_" + Guid.NewGuid().ToString("N")[..12];
        var settings = new Dictionary<string, string?> { ["Security:InternalTokens:IdentityKey"] = InternalServiceTokens.KeyBase64 };
        foreach (var module in new[] { "Catalog", "Requests", "Trust", "Tecnicos", "Reviews", "Media", "Assistant" })
        {
            settings["Mongo:Databases:" + module] = database;
        }

        return settings;
    }

    private static IMongoCollection<BsonDocument> Collection(Spec020Host host, string name) => host.Database.GetCollection<BsonDocument>(name);

    private static async Task DeleteAccountAsync(Spec020Host host, string person)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/api/v1/interno/cuentas/{person}/eliminada", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", InternalServiceTokens.Issue(person, "sin-elemento", ["cuenta"]));
        using var response = await host.Client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
    }

    private static Task<long> CountAsync(Spec020Host host, string collection, string field, string value) =>
        Collection(host, collection).CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq(field, value));

    [Fact]
    public async Task AccountDeleted_ErasesUsageNotesWaitlistsAndBlocks_OnlyOfThatPerson_CA_020_E06_CA_024_E01()
    {
        await using var host = await Spec020Host.StartAsync(Settings());
        var person = Guid.NewGuid().ToString("D");
        var other = Guid.NewGuid().ToString("D");
        foreach (var sub in new[] { person, other })
        {
            await Collection(host, "uso_ia").InsertOneAsync(new BsonDocument { { "usuarioId", sub }, { "creadoEn", DateTime.UtcNow } });
            await Collection(host, "bitacoras").InsertOneAsync(new BsonDocument { { "solicitudId", ObjectId.GenerateNewId() }, { "tecnicoId", sub } });
            await Collection(host, "listas_espera").InsertOneAsync(new BsonDocument { { "usuarioId", sub }, { "cp", "42800" } });
            await Collection(host, "oficios_pedidos").InsertOneAsync(new BsonDocument { { "usuarioId", sub }, { "textoNormalizado", "vidriero" } });
        }

        await Collection(host, "bloqueos").InsertOneAsync(new BsonDocument { { "_id", "par" }, { "bloqueaId", other }, { "bloqueadoId", person } });
        await Collection(host, "opiniones").InsertOneAsync(new BsonDocument
        {
            { "visitaId", ObjectId.GenerateNewId() }, { "tecnicoId", ObjectId.GenerateNewId() }, { "clienteId", person }, { "estrellas", 5 },
            { "comentario", "Comentario ficticio" }, { "fotos", new BsonArray { "foto-prueba" } }, { "anonimizada", false },
        });

        await DeleteAccountAsync(host, person);
        await DeleteAccountAsync(host, person);

        foreach (var (collection, field) in new[] { ("uso_ia", "usuarioId"), ("bitacoras", "tecnicoId"), ("listas_espera", "usuarioId"), ("oficios_pedidos", "usuarioId") })
        {
            (await CountAsync(host, collection, field, person)).Should().Be(0, collection);
            (await CountAsync(host, collection, field, other)).Should().Be(1, collection);
        }

        (await CountAsync(host, "bloqueos", "bloqueadoId", person)).Should().Be(0);
        var review = await Collection(host, "opiniones").Find(Builders<BsonDocument>.Filter.Eq("clienteId", person)).SingleAsync();
        review["fotos"].AsBsonArray.Should().BeEmpty();
        var record = await Collection(host, "cuentas_eliminadas").Find(Builders<BsonDocument>.Filter.Eq("_id", person)).SingleAsync();
        record["borradaEn"].IsValidDateTime.Should().BeTrue();
    }

    [Fact]
    public async Task Sweep_After365Days_DissociatesTheHistoryAndForgetsTheAccount_CA_020_E08()
    {
        await using var host = await Spec020Host.StartAsync(Settings());
        var person = Guid.NewGuid().ToString("D");
        var other = Guid.NewGuid().ToString("D");
        await Collection(host, "visitas").InsertOneAsync(new BsonDocument
        {
            { "_id", ObjectId.GenerateNewId() }, { "clienteId", other }, { "tecnicoUsuarioId", person }, { "estado", "terminada" }, { "codigoCifrado", "1.codigo" },
            { "trabajo", new BsonDocument { { "descripcion", "Trabajo ficticio" }, { "fotos", new BsonArray() } } },
        });
        await Collection(host, "opiniones").InsertOneAsync(new BsonDocument
        {
            { "visitaId", ObjectId.GenerateNewId() }, { "tecnicoId", ObjectId.GenerateNewId() }, { "clienteId", person }, { "estrellas", 4 }, { "comentario", "Comentario ficticio" },
        });
        var old = DateTime.UtcNow.AddDays(-366);
        await Collection(host, "cuentas_eliminadas").InsertOneAsync(new BsonDocument { { "_id", person }, { "eliminadaEn", old }, { "borradaEn", old }, { "intentadaEn", old } });

        using (var scope = host.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<DeletedAccountsSweeper>().SweepAsync(CancellationToken.None);
        }

        var visit = await Collection(host, "visitas").Find(Builders<BsonDocument>.Filter.Eq("clienteId", other)).SingleAsync();
        visit["tecnicoUsuarioId"].AsString.Should().StartWith("eliminada-");
        visit.Contains("codigoCifrado").Should().BeFalse();
        visit["trabajo"]["descripcion"].AsString.Should().BeEmpty();
        var review = await Collection(host, "opiniones").Find(Builders<BsonDocument>.Filter.Empty).SingleAsync();
        review["clienteId"].AsString.Should().Be(visit["tecnicoUsuarioId"].AsString);
        review.Contains("comentario").Should().BeFalse();
        review["estrellas"].AsInt32.Should().Be(4);
        (await CountAsync(host, "cuentas_eliminadas", "_id", person)).Should().Be(0);
    }
}
