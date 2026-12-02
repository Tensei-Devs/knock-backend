using System.Reflection;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Xunit;

namespace Knock.ArchitectureTest;

/// <summary>
/// Identidad y Mercado no tienen política de autorización de respaldo: una ruta sin atributo queda abierta. Cada acción de controlador y cada hub de Identidad, Mercado y
/// Mensajería declara autorización (<c>[Authorize]</c>, una política o un filtro de autorización) o figura en <see cref="_publicActions"/>; cada ruta mapeada a mano
/// figura en <see cref="_mappedEndpoints"/>. Agregar una ruta pública exige escribirla aquí con su motivo.
/// </summary>
public sealed partial class AutorizacionDeclaradaTests
{
    private static readonly string[] _services = ["Identity", "Market", "Messaging"];
    private static readonly string[] _mappingFolders = ["Knock.Identity.Api", "Knock.Market.Api", "Knock.Messaging.Api", "Knock.Hosting", "Knock.Hosting.Data", "Knock.Hosting.Mvc"];

    /// <summary>Acciones sin autorización declarada, como <c>Servicio:Controlador.Accion</c>. Cada una lleva su motivo.</summary>
    private static readonly string[] _publicActions =
    [
        // Entrada sin sesión de Knock: cada una valida su propia credencial (token de Firebase o de renovación).
        "Identity:AuthController.ExchangeFirebaseToken", // canjea el token de Firebase por la sesión (spec 015)
        "Identity:RefreshController.Refresh", // exige el token de renovación en el cuerpo (spec 016)
        "Identity:AccessRecoveryController.StartRecovery", // quien perdió el acceso no tiene sesión; token de Firebase y 202 uniforme (spec 039)
        "Identity:SuspensionAppealController.Appeal", // la persona suspendida no tiene sesión; token de Firebase reciente por SMS (spec 060)
        "Identity:SuspensionAppealController.Status", // misma credencial que la apelación (spec 060)
        // Pasos del panel previos a la sesión (spec 033), marcados con PanelSesionEndpoint.
        "Identity:PanelActivacionController.Activate", // enlace de un solo uso
        "Identity:PanelSesionController.VerifyPhone", // primer paso: token de Firebase
        "Identity:PanelSesionController.VerifyTotp", // segundo paso: desafío de un solo uso y TOTP
        "Identity:PanelCicloController.Renew", // cookie de renovación, encabezado X-Knock-Panel y Origin
        // Lectura pública del catálogo y de técnicos (specs 046 y TT-PRU-01): se usa antes de registrarse.
        "Market:OficiosController.List",
        "Market:OficiosController.Detail",
        "Market:ExplorarController.Explore",
        "Market:MapaController.Map",
        "Market:TecnicosController.Profile", // sin sesión solo entrega el resumen
        "Market:TecnicosController.Autocomplete",
        "Market:TecnicosController.List",
    ];

    /// <summary>
    /// Rutas mapeadas a mano, como <c>archivo: llamada</c>. No pasan por los atributos de un controlador, así que cada una se revisa aquí.
    /// </summary>
    private static readonly string[] _mappedEndpoints =
    [
        // Vida y readiness: sin datos; las consultan la plataforma y el despliegue.
        "Knock.Hosting/Health/HealthExtensions.cs: MapHealthChecks(LivenessPath",
        "Knock.Hosting/Health/HealthExtensions.cs: MapHealthChecks(ReadyPath", // MapKnockHealth
        "Knock.Hosting/Health/HealthExtensions.cs: MapHealthChecks(ReadyPath", // MapKnockReadiness
        "Knock.Identity.Api/Hosting/KnockApplicationExtensions.cs: MapGet(\"/health\"",
        "Knock.Messaging.Api/Program.cs: MapGet(\"/health\"",
        // Documentación del contrato: solo en Development.
        "Knock.Identity.Api/Hosting/OpenApiExtensions.cs: MapOpenApi(",
        "Knock.Identity.Api/Hosting/OpenApiExtensions.cs: MapScalarApiReference(",
        "Knock.Market.Api/Hosting/OpenApiExtensions.cs: MapOpenApi(",
        "Knock.Market.Api/Hosting/OpenApiExtensions.cs: MapScalarApiReference(",
        "Knock.Messaging.Api/Program.cs: MapOpenApi(",
        // Hub del chat: la autorización va en la clase (ver Cada_Hub_Declara_Autorizacion).
        "Knock.Messaging.Api/Modules/Chat/ChatModuleExtensions.cs: MapHub<ChatHub>(HubPath",
    ];

    [Fact]
    public void Cada_Accion_De_Controlador_Declara_Autorizacion_O_Es_Publica_A_Proposito()
    {
        var undeclared = new List<string>();
        foreach (var service in _services)
        {
            var actions = Types(service).Where(IsController).SelectMany(type => Actions(type).Select(method => (type, method))).ToList();
            actions.Should().NotBeEmpty($"la regla no puede pasar en vacío en {service}");
            undeclared.AddRange(actions.Where(action => !IsProtected(action.type, action.method)).Select(action => $"{service}:{action.type.Name}.{action.method.Name}"));
        }

        undeclared.Distinct(StringComparer.Ordinal).Should().BeEquivalentTo(
            _publicActions,
            "cada acción declara [Authorize], una política o un filtro de autorización, o se agrega a la lista pública con su motivo (y se quita de la lista al protegerla)");
    }

    [Fact]
    public void Cada_Hub_Declara_Autorizacion()
    {
        var hubs = _services.SelectMany(Types).Where(type => type is { IsClass: true, IsAbstract: false } && Ancestors(type).Any(t => t.FullName == "Microsoft.AspNetCore.SignalR.Hub")).ToList();

        hubs.Should().NotBeEmpty("Mensajería tiene el hub del chat");
        hubs.Where(hub => !HasAuthorizeData(hub.GetCustomAttributes(inherit: true)) || IsAnonymous(hub.GetCustomAttributes(inherit: true))).Select(hub => hub.Name).Should().BeEmpty();
    }

    [Fact]
    public void Cada_Ruta_Mapeada_A_Mano_Esta_Revisada()
    {
        var source = Path.Combine(RepositoryRoot(), "src");
        var calls = _mappingFolders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(source, folder), "*.cs", SearchOption.AllDirectories))
            .Select(path => (path, relative: Path.GetRelativePath(source, path).Replace('\\', '/')))
            .Where(file => !file.relative.Contains("/bin/", StringComparison.Ordinal) && !file.relative.Contains("/obj/", StringComparison.Ordinal))
            .SelectMany(file => EndpointMapping().Matches(File.ReadAllText(file.path)).Select(match => $"{file.relative}: {match.Groups["call"].Value}"))
            .ToList();

        calls.Should().BeEquivalentTo(_mappedEndpoints, "una ruta nueva mapeada a mano exige revisar su autorización y anotarla aquí");
    }

    private static Type[] Types(string service) => Assembly.Load($"Knock.{service}.Api").GetTypes();

    private static IEnumerable<Type> Ancestors(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    private static bool IsController(Type type) =>
        type is { IsClass: true, IsAbstract: false } && Ancestors(type).Any(t => t.FullName == "Microsoft.AspNetCore.Mvc.ControllerBase");

    /// <summary>Métodos con verbo o ruta HTTP, propios o heredados de un controlador base.</summary>
    private static IEnumerable<MethodInfo> Actions(Type type) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.DeclaringType!.Assembly == type.Assembly)
            .Where(method => !method.IsSpecialName && !Has(method.GetCustomAttributes(inherit: true), "NonActionAttribute"));

    private static bool IsProtected(Type type, MethodInfo method)
    {
        var attributes = type.GetCustomAttributes(inherit: true).Concat(method.GetCustomAttributes(inherit: true)).ToArray();

        // Un filtro de autorización propio (token de servicio) corre aunque haya [AllowAnonymous]; [AllowAnonymous] sí anula [Authorize].
        var ownFilter = attributes.Any(attribute => attribute.GetType().GetInterfaces().Any(i => i.Name is "IAuthorizationFilter" or "IAsyncAuthorizationFilter"));
        return ownFilter || (HasAuthorizeData(attributes) && !IsAnonymous(attributes));
    }

    private static bool HasAuthorizeData(object[] attributes) =>
        attributes.Any(attribute => attribute.GetType().GetInterfaces().Any(i => i.Name == "IAuthorizeData"));

    private static bool IsAnonymous(object[] attributes) =>
        attributes.Any(attribute => attribute.GetType().GetInterfaces().Any(i => i.Name == "IAllowAnonymous"));

    private static bool Has(object[] attributes, string name) => attributes.Any(attribute => attribute.GetType().Name == name);

    internal static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Knock.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Knock.slnx was not found above the test output directory.");
    }

    [GeneratedRegex(
        @"\.(?<call>(?:Map(?:Get|Post|Put|Patch|Delete|Methods|Fallback|FallbackToFile|Group|Hub|HealthChecks|GrpcService|StaticAssets|PrometheusScrapingEndpoint|OpenApi|ScalarApiReference)(?:<\w+>)?\(\s*(?:""[^""]*""|\w+)?|Map\(\s*""[^""]*""))",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 500)]
    private static partial Regex EndpointMapping();
}
