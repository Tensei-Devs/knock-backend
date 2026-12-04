using System.Reflection;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Knock.Market.Api.Common.Bandeja;
using Knock.Market.Api.Hosting;
using Knock.Market.Api.Modules.Requests.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Architecture;

/// <summary>
/// Spec 054, enmienda 2026-11-29 (CA-27, Mercado): cada tipo de evento que Mercado escribe en <c>outbox</c> está en exactamente una lista, la de entregas registradas en
/// <see cref="ModulesExtensions"/> o <see cref="DocumentoDeBandeja.TiposSinDestino"/>. Los tipos escritos se leen del código fuente de Knock.Market.Api en los puntos que escriben en la bandeja; una
/// expresión de tipo que la prueba no sabe resolver la hace fallar, para que un escritor nuevo no pase sin clasificar.
/// </summary>
public sealed partial class Spec054SinDestinoArquitecturaTests
{
    private static readonly string[] _specList =
    [
        "SolicitudCreada", "CotizacionRechazada", "CotizacionRetirada", "VisitaConfirmada", "VisitaEnCurso", "VisitaBloqueada",
        "VisitaCerrada", "AvisoConfianzaPreparado", "OpinionRespondida", "PeriodoDeOpinionCerrado",
    ];

    /// <summary>Parámetros que solo reenvían un tipo resuelto en otro punto de escritura que esta prueba también lee.</summary>
    private static readonly string[] _forwarded = ["type", "eventType", "message.Type", "tipo"];

    [Fact]
    public void La_Lista_Sin_Destino_De_Mercado_Es_La_De_La_Spec_CA_054_27()
    {
        DocumentoDeBandeja.TiposSinDestino.Should().BeEquivalentTo(_specList);
    }

    [Fact]
    public void Cada_Tipo_Que_Escribe_Mercado_Esta_En_Una_Sola_Lista_CA_054_27()
    {
        var delivered = RegisteredDeliveryTypes();
        var written = WrittenTypes(MarketSources(), out var unresolved);

        unresolved.Should().BeEmpty("cada punto que escribe en outbox debe tener un tipo que la prueba pueda clasificar");
        delivered.Should().Contain(["ReporteNoTerminadoCreado", "CotizacionEnviada", "CambioDeOficio"], "la regla no debe pasar en vacío");
        written.Should().Contain(_specList, "cada tipo de la lista sin destino se escribe de verdad; si ya no, la lista está vieja");
        delivered.Intersect(DocumentoDeBandeja.TiposSinDestino).Should().BeEmpty("un tipo no puede estar en las dos listas");
        written.Where(type => delivered.Contains(type) == DocumentoDeBandeja.TiposSinDestino.Contains(type)).Should().BeEmpty("cada tipo escrito está en exactamente una lista");
    }

    [Fact]
    public void Un_Tipo_Nuevo_Sin_Clasificar_Hace_Fallar_La_Regla_CA_054_27()
    {
        const string source = """
            await outbox.AddAsync(transaction, OutboxMessage.Create("TipoOlvidado", id.ToString(), payload, now), token);
            await outbox.AddAsync(transaction, OutboxMessage.Create(SomeUnknownValue, id.ToString(), payload, now), token);
            """;

        var written = WrittenTypes([source], out var unresolved);

        written.Should().Contain("TipoOlvidado");
        unresolved.Should().ContainSingle().Which.Should().Be("SomeUnknownValue");
        var delivered = RegisteredDeliveryTypes();
        written.Where(type => delivered.Contains(type) == DocumentoDeBandeja.TiposSinDestino.Contains(type)).Should().Contain("TipoOlvidado");
    }

    [Fact]
    public void Todo_Escritor_De_Outbox_Usa_El_Documento_Comun_CA_054_27()
    {
        var writers = MarketSourceFiles()
            .Where(file => OutboxCollectionReference().IsMatch(File.ReadAllText(file)) && File.ReadAllText(file).Contains("InsertOne", StringComparison.Ordinal))
            .ToList();

        writers.Should().HaveCountGreaterThanOrEqualTo(3, "MongoOutbox, ReviewStore y TradeAdminStore escriben en outbox");
        writers.Where(file => !File.ReadAllText(file).Contains("DocumentoDeBandeja.Nuevo(", StringComparison.Ordinal)).Should().BeEmpty(
            "el estado inicial (pendiente o sin_destino) sale de un solo lugar");
    }

    /// <summary>Los tipos de las entregas que registra <see cref="ModulesExtensions"/>: cada registro se construye con dependencias de mentira solo para leer su <c>Tipo</c>.</summary>
    private static HashSet<string> RegisteredDeliveryTypes()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var registrations = new ServiceCollection().AddKnockModules(configuration, isDevelopment: false)
            .Where(descriptor => descriptor.ServiceType == typeof(IEntregaDeBandeja))
            .ToList();
        using var provider = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton(Options.Create(new BandejaOptions()))
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IHttpClientFactory>(new NoHttp())
            .AddSingleton<IDestinatariosDeAviso>(new NoRecipients())
            .AddSingleton<IVisitPhotoPublication>(new NoPublication())
            .BuildServiceProvider();

        return [.. registrations.Select(descriptor => ((IEntregaDeBandeja)(descriptor.ImplementationFactory is { } factory
            ? factory(provider)
            : ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType!))).Tipo)];
    }

    private static HashSet<string> WrittenTypes(IEnumerable<string> sources, out List<string> unresolved)
    {
        var constants = MarketConstants();
        var types = new HashSet<string>(StringComparer.Ordinal);
        unresolved = [];
        foreach (var raw in sources)
        {
            var source = Whitespace().Replace(raw, " ");
            foreach (var expression in TypeArgument().Matches(source).Select(match => match.Groups["e"].Value.Trim()))
            {
                if (Declaration().IsMatch(expression) || _forwarded.Contains(expression))
                {
                    continue;
                }

                var literals = Literal().Matches(expression).Select(match => match.Groups["v"].Value).ToList();
                if (literals.Count > 0)
                {
                    types.UnionWith(literals);
                }
                else if (Resolve(constants, expression) is { } value)
                {
                    types.Add(value);
                }
                else
                {
                    unresolved.Add(expression);
                }
            }

            // Los tipos que se reenvían por un parámetro (eventType) llegan como literal en la llamada.
            foreach (Match call in ForwardingCall().Matches(source))
            {
                types.UnionWith(UpperLiteral().Matches(call.Groups["args"].Value).Select(match => match.Groups["v"].Value));
            }
        }

        return types;
    }

    private static string? Resolve(Dictionary<string, List<string>> constants, string expression)
    {
        var name = expression.Split('.')[^1];
        var owner = expression.Contains('.', StringComparison.Ordinal) ? expression.Split('.')[^2] : null;
        var key = owner is null ? name : $"{owner}.{name}";
        return constants.TryGetValue(key, out var values) && values.Distinct(StringComparer.Ordinal).Count() == 1 ? values[0] : null;
    }

    /// <summary>Constantes de texto del ensamblado de Mercado, por nombre (<c>Campo</c>) y por tipo y nombre (<c>Tipo.Campo</c>).</summary>
    private static Dictionary<string, List<string>> MarketConstants()
    {
        var constants = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var type in ModuleCatalog.ApiAssembly.GetTypes())
        {
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string)))
            {
                // Con la cobertura del CI (ensamblado instrumentado) algunas constantes pierden su valor en los metadatos: se omiten. Si una
                // expresión de los puntos de escritura dependiera de una de ellas, quedaría sin resolver y la prueba falla igual.
                if (!TryConstant(field, out var value))
                {
                    continue;
                }

                foreach (var key in new[] { field.Name, $"{type.Name}.{field.Name}" })
                {
                    if (!constants.TryGetValue(key, out var values))
                    {
                        constants[key] = values = [];
                    }

                    values.Add(value);
                }
            }
        }

        return constants;
    }

    private static bool TryConstant(FieldInfo field, out string value)
    {
        try
        {
            value = (string)field.GetRawConstantValue()!;
            return value is not null;
        }
        catch (NotSupportedException)
        {
            value = string.Empty;
            return false;
        }
    }

    private static List<string> MarketSourceFiles()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Knock.slnx")))
        {
            root = root.Parent;
        }

        var market = Path.Combine(root?.FullName ?? throw new InvalidOperationException("Knock.slnx was not found above the test output directory."), "src", "Knock.Market.Api");
        var separator = Path.DirectorySeparatorChar;
        return [.. Directory.EnumerateFiles(market, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{separator}obj{separator}", StringComparison.Ordinal) && !file.Contains($"{separator}bin{separator}", StringComparison.Ordinal))];
    }

    private static IEnumerable<string> MarketSources() => MarketSourceFiles().Select(File.ReadAllText);

    /// <summary>El primer argumento de tipo en cada punto que escribe en la bandeja: el mensaje, el documento común, los eventos de visitas y de opiniones.</summary>
    [GeneratedRegex(@"(?:OutboxMessage\.Create(?:Version)?\(|ProposalEvent\(|AddEventAsync\(\s*\w+\s*,|DocumentoDeBandeja\.Nuevo\(\s*[^,]+,)\s*(?<e>[^,()]+(?:\([^()]*\))?[^,()]*?)\s*,")]
    private static partial Regex TypeArgument();

    [GeneratedRegex(@"(?:CloseFinalQuoteAsync|ResolveAdjustmentAsync)\((?<args>[^;]*?)\);")]
    private static partial Regex ForwardingCall();

    [GeneratedRegex(@"""(?<v>\w+)""")]
    private static partial Regex Literal();

    [GeneratedRegex(@"""(?<v>[A-Z]\w+)""")]
    private static partial Regex UpperLiteral();

    [GeneratedRegex(@"^[\w<>?]+ \w+$")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"""outbox""|GetCollection<BsonDocument>\(OutboxCollection\)")]
    private static partial Regex OutboxCollectionReference();

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("La prueba no envía nada.");
    }

    private sealed class NoPublication : IVisitPhotoPublication
    {
        public Task<bool> SyncAsync(ObjectId visitId, CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class NoRecipients : IDestinatariosDeAviso
    {
        public Task<string?> ClientAsync(string requestId, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

        public Task<string?> InvitedTechnicianAsync(string requestId, string technicianId, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

        public Task<string?> QuotingTechnicianAsync(string requestId, string technicianId, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

        public Task<string?> VisitAsync(string requestId, string quoteId, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

        public Task<PersonasDeVisita?> VisitPeopleAsync(string visitId, CancellationToken cancellationToken) => Task.FromResult<PersonasDeVisita?>(null);
    }
}
