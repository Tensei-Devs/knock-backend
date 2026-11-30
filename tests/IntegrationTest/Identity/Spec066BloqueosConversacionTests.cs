extern alias MessagingApi;

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Knock.IntegrationTest.Conversaciones;
using Knock.IntegrationTest.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;
using BlockEvent = MessagingApi::Knock.Messaging.Api.Modules.Bloqueos.Dtos.EventoDeBloqueo;
using MessagingBlocks = MessagingApi::Knock.Messaging.Api.Modules.Bloqueos.Services.BloqueosService;

namespace Knock.IntegrationTest.Identity;

public sealed class Spec066BloqueosConversacionTests
{
    private const string _chat = "/api/v1/me/bloqueos/conversaciones";
    private const string _people = "/api/v1/me/bloqueos";

    [Fact]
    public async Task Block_StoresTheChatLabelAndOneBlockUnderConcurrency_CA_066_01_CA_066_03_CA_066_13_CA_043_E01()
    {
        var counterpart = Guid.NewGuid().ToString("D");
        using var messaging = new MessagingHandler(HttpStatusCode.OK, counterpart);
        await using var host = await WithMessagingAsync(messaging);
        var conversation = ObjectId.GenerateNewId();
        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => host.SendAsync(HttpMethod.Post, $"{_chat}/{conversation}", host.Caller)));
        using var attemptA = responses[0];
        using var attemptB = responses[1];
        var first = responses.Should().ContainSingle(response => response.StatusCode == HttpStatusCode.Created).Which;
        var repeated = responses.Should().ContainSingle(response => response.StatusCode == HttpStatusCode.Conflict).Which;
        using var chat = await host.SendAsync(HttpMethod.Get, _chat, host.Caller);
        using var people = await host.SendAsync(HttpMethod.Get, _people, host.Caller);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        repeated.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await SafetyHost.ReadAsync(repeated)).GetProperty("code").GetString().Should().Be("already_blocked");
        var blockId = (await SafetyHost.ReadAsync(first)).GetProperty("bloqueoId").GetString();
        var record = await host.Blocks.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
        record["_id"].AsObjectId.ToString().Should().Be(blockId);
        record["bloqueadoId"].AsString.Should().Be(counterpart);
        record["origen"].AsString.Should().Be("conversacion");
        record["etiqueta"].AsString.Should().Be("Marcos R. · Plomería");
        var deliveries = await host.Outbox.Find(Builders<BsonDocument>.Filter.Eq("tipo", "BloqueoCreado")).ToListAsync();
        deliveries.Should().HaveCount(2, "una entrega del mismo bloqueo por servicio destinatario");
        messaging.Subject.Should().Be(host.Caller);
        messaging.Permission.Should().Be("conversacion_contraparte");
        messaging.Path.Should().Be($"/api/v1/interno/conversaciones/{conversation}/contraparte");

        chat.StatusCode.Should().Be(HttpStatusCode.OK);
        people.StatusCode.Should().Be(HttpStatusCode.OK);
        var item = (await SafetyHost.ReadAsync(chat)).GetProperty("items").EnumerateArray().Should().ContainSingle().Which;
        item.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("bloqueoId", "etiqueta", "bloqueadoEn");
        item.GetProperty("bloqueoId").GetString().Should().Be(blockId);
        (await SafetyHost.ReadAsync(people)).GetProperty("items").GetArrayLength().Should().Be(0);

        await host.SeedUserAsync("Otro participante", counterpart);
        var otherCaller = Guid.NewGuid().ToString("D");
        using var legacy = await host.SendAsync(HttpMethod.Post, $"/api/v1/usuarios/{counterpart}/bloqueo", otherCaller);
        using var conflictWithLegacy = await host.SendAsync(HttpMethod.Post, $"{_chat}/{conversation}", otherCaller);
        legacy.StatusCode.Should().Be(HttpStatusCode.Created);
        conflictWithLegacy.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await host.CountAsync()).Should().Be(2, "el bloqueo de origen usuario impide crear otro para el mismo par");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.NotFound, "conversation_not_found")]
    [InlineData(HttpStatusCode.Forbidden, HttpStatusCode.ServiceUnavailable, "messaging_unavailable")]
    public async Task Block_RejectsMissingConversationOrMessagingFailureWithoutWriting_CA_066_04_CA_066_08(HttpStatusCode from, HttpStatusCode expected, string code)
    {
        using var messaging = new MessagingHandler(from, Guid.NewGuid().ToString("D"));
        await using var host = await WithMessagingAsync(messaging);
        using var response = await host.SendAsync(HttpMethod.Post, $"{_chat}/{ObjectId.GenerateNewId()}", host.Caller);

        response.StatusCode.Should().Be(expected);
        (await SafetyHost.ReadAsync(response)).GetProperty("code").GetString().Should().Be(code);
        (await host.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Unblock_RequiresTheOwnerAndRemovesTheRecordOnlyOnce_CA_066_09()
    {
        using var messaging = new MessagingHandler(HttpStatusCode.OK, Guid.NewGuid().ToString("D"));
        await using var host = await WithMessagingAsync(messaging);
        using var created = await host.SendAsync(HttpMethod.Post, $"{_chat}/{ObjectId.GenerateNewId()}", host.Caller);
        var id = (await SafetyHost.ReadAsync(created)).GetProperty("bloqueoId").GetString();
        using var other = await host.SendAsync(HttpMethod.Delete, $"{_people}/{id}", Guid.NewGuid().ToString("D"));
        using var owner = await host.SendAsync(HttpMethod.Delete, $"{_people}/{id}", host.Caller);
        using var repeated = await host.SendAsync(HttpMethod.Delete, $"{_people}/{id}", host.Caller);

        other.StatusCode.Should().Be(HttpStatusCode.NotFound);
        owner.StatusCode.Should().Be(HttpStatusCode.NoContent);
        repeated.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SafetyHost.ReadAsync(other)).GetProperty("code").GetString().Should().Be("block_not_found");
        (await SafetyHost.ReadAsync(repeated)).GetProperty("code").GetString().Should().Be("block_not_found");
        (await host.CountAsync()).Should().Be(0);
        var deliveries = await host.Outbox.Find(Builders<BsonDocument>.Filter.Eq("tipo", "BloqueoEliminado")).ToListAsync();
        deliveries.Should().HaveCount(2, "una entrega por destinatario, sin duplicados al reintentar");
    }

    [Fact]
    public async Task AnonymousAndMalformedRequestsAreRejectedBeforeMessaging_CA_066_11()
    {
        using var messaging = new MessagingHandler(HttpStatusCode.OK, Guid.NewGuid().ToString("D"));
        await using var host = await WithMessagingAsync(messaging);

        using var noToken = await host.SendAsync(HttpMethod.Post, $"{_chat}/{ObjectId.GenerateNewId()}", null);
        using var badConversation = await host.SendAsync(HttpMethod.Post, $"{_chat}/invalid-conversation", host.Caller);
        using var badBlock = await host.SendAsync(HttpMethod.Delete, $"{_people}/invalid-block", host.Caller);
        using var badLimit = await host.SendAsync(HttpMethod.Get, $"{_chat}?limite=51", host.Caller);

        noToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        noToken.Headers.CacheControl?.NoStore.Should().BeTrue();
        badConversation.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        badBlock.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        badLimit.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var conversationError = await badConversation.Content.ReadAsStringAsync();
        conversationError.Should().Contain("conversacionId").And.NotContain("invalid-conversation");
        var blockError = await badBlock.Content.ReadAsStringAsync();
        blockError.Should().Contain("bloqueoId").And.NotContain("invalid-block");
        messaging.Path.Should().BeNull("la validación y sesión se comprueban antes de consultar Mensajería");
    }

    [Fact]
    public async Task UnconfiguredMessagingReturns503AndWritesNothing_CA_066_08()
    {
        await using var host = await SafetyHost.StartAsync();
        using var response = await host.SendAsync(HttpMethod.Post, $"{_chat}/{ObjectId.GenerateNewId()}", host.Caller);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await SafetyHost.ReadAsync(response)).GetProperty("code").GetString().Should().Be("messaging_unavailable");
        (await host.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task TechnicianCanBlockAClosedChatAndKeepsTheOriginalLabel_CA_066_02_CA_066_04_CA_066_12_CA_066_15()
    {
        await using var chat = await ConversacionesScenario.StartAsync();
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var messaging = await chat.CopyAsync(new Dictionary<string, string?> { ["Security:InternalTokens:IdentityKey"] = key });
        var conversations = chat.Database.GetCollection<BsonDocument>("conversaciones");
        var match = Builders<BsonDocument>.Filter.Eq("_id", ObjectId.Parse(chat.ConversationId));
        await conversations.UpdateOneAsync(match, Builders<BsonDocument>.Update.Set("estado", "cerrada").Set("motivoCierre", "closure-before-block"));

        await using var identity = await WithMessagingAsync(messaging.Server.CreateHandler(), key);
        await identity.SeedUserAsync("Nombre privado de prueba", chat.Client);
        var path = $"{_chat}/{chat.ConversationId}";
        using var stranger = await identity.SendAsync(HttpMethod.Post, path, chat.Outsider);
        using var missing = await identity.SendAsync(HttpMethod.Post, $"{_chat}/{ObjectId.GenerateNewId()}", chat.Outsider);
        using var createdByTechnician = await identity.SendAsync(HttpMethod.Post, path, chat.Technician);
        using var createdByCustomer = await identity.SendAsync(HttpMethod.Post, path, chat.Client);
        stranger.StatusCode.Should().Be(HttpStatusCode.NotFound);
        stranger.Headers.CacheControl?.NoStore.Should().BeTrue();
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var strangerProblem = await SafetyHost.ReadAsync(stranger);
        var missingProblem = await SafetyHost.ReadAsync(missing);
        foreach (var field in new[] { "code", "title", "status", "instance" })
        {
            strangerProblem.GetProperty(field).ToString().Should().Be(missingProblem.GetProperty(field).ToString());
            strangerProblem.GetProperty(field).ToString().Should().NotContain(chat.ConversationId);
        }

        createdByTechnician.StatusCode.Should().Be(HttpStatusCode.Created);
        createdByCustomer.StatusCode.Should().Be(HttpStatusCode.Created);
        var projection = messaging.Services.GetRequiredService<MessagingBlocks>();
        await projection.ApplyAsync(new BlockEvent("s066-preclosed", "BloqueoCreado", chat.Technician, chat.Client, DateTime.UtcNow), CancellationToken.None);
        var closed = await chat.ConversationAsync();
        closed["estado"].AsString.Should().Be("cerrada");
        closed["motivoCierre"].AsString.Should().Be("closure-before-block");
        await conversations.UpdateOneAsync(match, Builders<BsonDocument>.Update.Set("tecnicoPublico.nombre", "Nombre público nuevo"));

        using var listForTechnician = await identity.SendAsync(HttpMethod.Get, _chat, chat.Technician);
        using var listForCustomer = await identity.SendAsync(HttpMethod.Get, _chat, chat.Client);
        var technicianList = await listForTechnician.Content.ReadAsStringAsync();
        technicianList.Should().NotContain(chat.Client).And.NotContain(chat.ConversationId).And.NotContain("Nombre privado de prueba");
        var item = JsonElement.Parse(technicianList).GetProperty("items").EnumerateArray().Should().ContainSingle().Which;
        item.GetProperty("etiqueta").GetString().Should().Be("Cliente de Centro · Plomería");
        var snapshot = (await SafetyHost.ReadAsync(listForCustomer)).GetProperty("items").EnumerateArray().Should().ContainSingle().Which;
        snapshot.GetProperty("etiqueta").GetString().Should().Be("Técnico de prueba · Plomería");

        var technicianBlock = (await SafetyHost.ReadAsync(createdByTechnician)).GetProperty("bloqueoId").GetString();
        using var removed = await identity.SendAsync(HttpMethod.Delete, $"{_people}/{technicianBlock}", chat.Technician);
        removed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var remaining = await identity.Blocks.Find(FilterDefinition<BsonDocument>.Empty).SingleAsync();
        remaining["bloqueaId"].AsString.Should().Be(chat.Client, "deshacer no elimina el bloqueo de la otra parte");
    }

    [Fact]
    public async Task MutationAndReadLimitsAreSharedAndReturnRetryAfter_CA_066_11()
    {
        using var messaging = new MessagingHandler(HttpStatusCode.NotFound, Guid.NewGuid().ToString("D"));
        await using var host = await WithMessagingAsync(messaging);
        var chatPath = $"{_chat}/{ObjectId.GenerateNewId()}";
        var deletePath = $"{_people}/{ObjectId.GenerateNewId()}";
        for (var i = 0; i < 15; i++)
        {
            using var post = await host.SendAsync(HttpMethod.Post, chatPath, host.Caller);
            using var delete = await host.SendAsync(HttpMethod.Delete, deletePath, host.Caller);
            post.StatusCode.Should().Be(HttpStatusCode.NotFound);
            delete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using var blockedPost = await host.SendAsync(HttpMethod.Post, chatPath, host.Caller);
        using var blockedDelete = await host.SendAsync(HttpMethod.Delete, deletePath, host.Caller);
        foreach (var response in new[] { blockedPost, blockedDelete })
        {
            response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            response.Headers.Contains("Retry-After").Should().BeTrue();
            response.Headers.CacheControl?.NoStore.Should().BeTrue();
        }

        messaging.Calls.Should().Be(15, "el límite debe detener el POST antes de llamar a Mensajería");
        for (var i = 0; i < 120; i++)
        {
            using var read = await host.SendAsync(HttpMethod.Get, _chat, host.Caller);
            read.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        using var blockedRead = await host.SendAsync(HttpMethod.Get, _chat, host.Caller);
        blockedRead.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blockedRead.Headers.Contains("Retry-After").Should().BeTrue();
    }

    [Fact]
    public async Task MessagingTimeoutFailsClosed_CA_066_08()
    {
        using var messaging = new MessagingHandler(HttpStatusCode.OK, Guid.NewGuid().ToString("D"), TimeSpan.FromSeconds(10));
        await using var host = await WithMessagingAsync(messaging);
        using var response = await host.SendAsync(HttpMethod.Post, $"{_chat}/{ObjectId.GenerateNewId()}", host.Caller);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await SafetyHost.ReadAsync(response)).GetProperty("code").GetString().Should().Be("messaging_unavailable");
        (await host.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task BothListsPageIndependentlyWithoutExposingTheOtherOrigin_CA_066_13_CA_043_E01()
    {
        await using var host = await SafetyHost.StartAsync();
        var documents = new List<BsonDocument>();
        for (var i = 0; i < 4; i++)
        {
            var target = await host.SeedUserAsync($"Participante {i}");
            var record = new BsonDocument
            {
                ["_id"] = ObjectId.GenerateNewId(),
                ["bloqueaId"] = host.Caller,
                ["bloqueadoId"] = target,
                ["creadoEn"] = DateTime.UtcNow,
            };
            if (i % 2 == 0)
            {
                record["origen"] = "conversacion";
                record["etiqueta"] = $"Etiqueta {i}";
            }

            documents.Add(record);
        }

        await host.Blocks.InsertManyAsync(documents);
        foreach (var (route, indices) in new[] { (_chat, new[] { 2, 0 }), (_people, new[] { 3, 1 }) })
        {
            using var first = await host.SendAsync(HttpMethod.Get, $"{route}?limite=1", host.Caller);
            var page = await SafetyHost.ReadAsync(first);
            var firstItem = page.GetProperty("items").EnumerateArray().Should().ContainSingle().Which;
            firstItem.GetProperty("bloqueoId").GetString().Should().Be(documents[indices[0]]["_id"].AsObjectId.ToString());
            var cursor = page.GetProperty("nextCursor").GetString()!;
            using var second = await host.SendAsync(HttpMethod.Get, $"{route}?limite=1&cursor={Uri.EscapeDataString(cursor)}", host.Caller);
            var last = await SafetyHost.ReadAsync(second);
            var lastItem = last.GetProperty("items").EnumerateArray().Should().ContainSingle().Which;
            lastItem.GetProperty("bloqueoId").GetString().Should().Be(documents[indices[1]]["_id"].AsObjectId.ToString());
            last.TryGetProperty("nextCursor", out _).Should().BeFalse();
        }
    }

    [Fact]
    public async Task PublicChatBlockingDoesNotLeakCounterpartInLogsOrTraces_CA_066_05()
    {
        const string privateName = "Nombre privado de contraparte 066";
        const string privatePhone = "+15550100660";
        var counterpart = Guid.NewGuid().ToString("D");
        var conversation = ObjectId.GenerateNewId().ToString();
        var traces = new QueryTraceCapture();
        using var messaging = new MessagingHandler(HttpStatusCode.OK, counterpart);
        var settings = new Dictionary<string, string?>(QueryLeakDetector.VerboseSettings)
        {
            ["Services:Messaging:BaseUrl"] = "https://knock-messaging.example.test/",
            ["Services:Messaging:InternalKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Observability:SamplingRatio"] = "1",
        };
        await using var host = await SafetyHost.StartAsync(settings, services =>
        {
            services.AddHttpClient("safety-messaging-counterparts").ConfigurePrimaryHttpMessageHandler(() => messaging);
            traces.Configure(services);
        });
        await host.SeedUserAsync(privateName, counterpart);
        const string publicLabel = "Marcos R. · Plomería";
        var forbidden = new[] { counterpart, privateName, privatePhone, conversation };

        var logs = await ConsoleCapture.RunAsync(async () =>
        {
            using var created = await host.SendAsync(HttpMethod.Post, $"{_chat}/{conversation}", host.Caller);
            created.StatusCode.Should().Be(HttpStatusCode.Created);
            var blockId = (await SafetyHost.ReadAsync(created)).GetProperty("bloqueoId").GetString();

            using var conflict = await host.SendAsync(HttpMethod.Post, $"{_chat}/{conversation}", host.Caller);
            using var chatList = await host.SendAsync(HttpMethod.Get, _chat, host.Caller);
            using var peopleList = await host.SendAsync(HttpMethod.Get, _people, host.Caller);
            using var removed = await host.SendAsync(HttpMethod.Delete, $"{_people}/{blockId}", host.Caller);
            using var missing = await host.SendAsync(HttpMethod.Delete, $"{_people}/{blockId}", host.Caller);

            conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
            chatList.StatusCode.Should().Be(HttpStatusCode.OK);
            peopleList.StatusCode.Should().Be(HttpStatusCode.OK);
            removed.StatusCode.Should().Be(HttpStatusCode.NoContent);
            missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
            foreach (var response in new[] { created, conflict, chatList, peopleList, removed, missing })
            {
                var body = await response.Content.ReadAsStringAsync();
                foreach (var value in forbidden)
                {
                    body.Should().NotContain(value);
                }
            }

            var item = (await SafetyHost.ReadAsync(chatList)).GetProperty("items").EnumerateArray().Should().ContainSingle().Which;
            item.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("bloqueoId", "etiqueta", "bloqueadoEn");
            item.GetProperty("etiqueta").GetString().Should().Be(publicLabel);
        });

        var captured = await traces.ReadServerSpansAsync();
        captured.Should().HaveCount(6, "cada petición pública del escenario debe exportar una traza");
        captured.Select(span => span["url.path"]).Should().Contain(_chat).And.Contain(_people);
        logs.Should().Contain(_chat, "la captura debe observar las peticiones reales");
        var telemetry = JsonSerializer.Serialize(captured);
        foreach (var value in forbidden.Append(publicLabel))
        {
            logs.Should().NotContain(value);
            telemetry.Should().NotContain(value);
        }
    }

    private static Task<SafetyHost> WithMessagingAsync(HttpMessageHandler handler, string? key = null) =>
        SafetyHost.StartAsync(
            new Dictionary<string, string?>
            {
                ["Services:Messaging:BaseUrl"] = "https://knock-messaging.example.test/",
                ["Services:Messaging:InternalKey"] = key ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            },
            services => services.AddHttpClient("safety-messaging-counterparts").ConfigurePrimaryHttpMessageHandler(() => handler));

    private sealed class MessagingHandler(HttpStatusCode status, string counterpart, TimeSpan? delay = null) : HttpMessageHandler
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public string? Subject { get; private set; }
        public string? Permission { get; private set; }
        public string? Path { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            var token = new JsonWebTokenHandler().ReadJsonWebToken(request.Headers.Authorization!.Parameter);
            Subject = token.GetClaim("usuarioId").Value;
            Permission = token.GetClaim("permisos").Value;
            Path = request.RequestUri?.AbsolutePath;

            if (delay is { } latency)
            {
                await Task.Delay(latency, cancellationToken);
            }

            var body = JsonSerializer.Serialize(new { contraparteUsuarioId = counterpart, etiqueta = "Marcos R. · Plomería" });
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
