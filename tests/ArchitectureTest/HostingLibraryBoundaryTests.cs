using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using NetArchTest.Rules;
using Xunit;

namespace Knock.ArchitectureTest;

/// <summary>
/// Fronteras de la biblioteca técnica compartida (spec 055): no conoce a ningún servicio ni a <c>Knock.Contracts</c>, no tiene controladores ni módulos de negocio,
/// y los servicios ya no definen las piezas que se movieron en la etapa 1.
/// </summary>
public class HostingLibraryBoundaryTests
{
    private const string _library = "Knock.Hosting";

    private static readonly string[] _projects = ["Knock.Gateway", "Knock.Identity.Api", "Knock.Messaging.Api", "Knock.Market.Api"];

    /// <summary>Piezas de la etapa 1 (R-10 y R-11): si vuelven a aparecer en un servicio, es una copia nueva (R-09).</summary>
    private static readonly string[] _stage1Types =
        ["ForwardedHeadersExtensions", "TelemetryRedactor", "CoordinatePairs", "TelemetryRedactionProcessor", "LogRedactionProcessor", "RedactingJsonFormatter"];

    /// <summary>Piezas de la etapa 2 (R-08, KNOCK-280): el limitador vive en la biblioteca; el gateway conserva solo sus middlewares.</summary>
    private static readonly string[] _stage2Types = ["SharedRateLimiter", "RedisRequestCounter", "RateLimitingExtensions", "IRequestCounter"];

    /// <summary>Piezas de la etapa 3 (R-08, KNOCK-281) ya movidas: si vuelven a aparecer en un servicio, es una copia nueva (R-09).</summary>
    private static readonly string[] _stage3Types =
    [
        "LoggingExtensions", "ObservabilityExtensions", "RedisExtensions", "HealthExtensions", "MongoExtensions", "SecurityHeadersMiddleware", "HstsExtensions", "JwtSettings",
        "JsonCompressionMiddleware", "ProblemResponses", "ProblemDetailsExtensions", "RequestBodyLimitMiddleware", "CorsMiddleware", "CorsExtensions",
        "SecurityExtensions", "SecuritySettings", "SecuritySettingsValidator",
    ];

    private const string _mvcLibrary = "Knock.Hosting.Mvc";

    /// <summary>Piezas que dependen de MVC (KNOCK-266, enmienda de 055 pendiente de firma): viven en <c>Knock.Hosting.Mvc</c>; los servicios no las vuelven a definir.</summary>
    private static readonly string[] _mvcTypes = ["ApiVersioningExtensions", "ModelStateProblems"];

    public static TheoryData<string> Projects
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var project in _projects)
            {
                data.Add(project);
            }

            return data;
        }
    }

    [Fact]
    public void No_Referencia_Servicios_Ni_Contratos_CA_055_01()
    {
        var references = Assembly.Load(_library).GetReferencedAssemblies().Select(a => a.Name).ToList();

        references.Should().NotContain([.. _projects, "Knock.Contracts"]);
    }

    [Fact]
    public void Sin_Controladores_Ni_Modulos_CA_055_02()
    {
        var types = Types.InAssembly(Assembly.Load(_library));

        types.ShouldNot().Inherit<ControllerBase>().GetResult().IsSuccessful.Should().BeTrue();
        types.That().ResideInNamespaceContaining(".Modules.").GetTypes().Should().BeEmpty();
    }

    [Fact]
    public void La_Regla_Puede_Fallar_CA_055_02()
    {
        // Caso negativo: la misma regla encuentra los controladores de un servicio.
        Types.InAssembly(Assembly.Load("Knock.Market.Api")).ShouldNot().Inherit<ControllerBase>().GetResult().IsSuccessful.Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Projects))]
    public void Servicios_Sin_Copias_De_La_Etapa_1_CA_055_03(string project)
    {
        var assembly = Assembly.Load(project);

        assembly.GetTypes().Select(t => t.Name).Should().NotContain(_stage1Types);
        assembly.GetReferencedAssemblies().Select(a => a.Name).Should().Contain(_library);
    }

    [Fact]
    public void Gateway_Sin_Copia_Propia_De_Los_Encabezados_Reenviados_CA_055_03() =>
        Assembly.Load("Knock.Gateway").GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Select(m => m.Name).Should().NotContain("AddKnockGatewayForwardedHeaders");

    [Theory]
    [MemberData(nameof(Projects))]
    public void Servicios_Sin_Copias_De_La_Etapa_2_CA_055_11(string project) =>
        Assembly.Load(project).GetTypes().Select(t => t.Name).Should().NotContain(_stage2Types);

    [Theory]
    [MemberData(nameof(Projects))]
    public void Servicios_Sin_Copias_Del_Catalogo_CA_055_12(string project) =>
        Assembly.Load(project).GetTypes().Select(t => t.Name).Should().NotContain(_stage3Types);

    [Theory]
    [InlineData("Knock.Identity.Api", false)]
    [InlineData("Knock.Market.Api", true)]
    [InlineData("Knock.Messaging.Api", true)]
    public void Servicios_Sin_Copias_De_Las_Piezas_De_Mvc_CA_055_12(string project, bool alsoPrivateNoStore)
    {
        // El PrivateNoStoreAttribute de Identidad es otro (filtro de recurso de Direcciones) y no es copia del de Mercado y Mensajería.
        var forbidden = alsoPrivateNoStore ? [.. _mvcTypes, "PrivateNoStoreAttribute"] : _mvcTypes;
        var assembly = Assembly.Load(project);

        assembly.GetTypes().Select(t => t.Name).Should().NotContain(forbidden);
        assembly.GetReferencedAssemblies().Select(a => a.Name).Should().Contain(_mvcLibrary);
    }

    [Fact]
    public void Gateway_Y_Hosting_No_Dependen_De_Mvc_CA_055_12()
    {
        // Separar Knock.Hosting.Mvc evita que el gateway (sin controladores) arrastre Asp.Versioning.Mvc.
        foreach (var name in new[] { _library, "Knock.Gateway", "Knock.Hosting.Data" })
        {
            Assembly.Load(name).GetReferencedAssemblies().Select(a => a.Name).Should().NotContain([_mvcLibrary, "Asp.Versioning.Mvc", "Asp.Versioning.Http"], name);
        }
    }

    [Fact]
    public void Hosting_Mvc_No_Referencia_Servicios_Ni_Contratos_Ni_Datos_CA_055_01()
    {
        var assembly = Assembly.Load(_mvcLibrary);

        assembly.GetReferencedAssemblies().Select(a => a.Name).Should().NotContain([.. _projects, "Knock.Contracts", "Knock.Hosting.Data", "MongoDB.Driver"]);
        Types.InAssembly(assembly).ShouldNot().Inherit<ControllerBase>().GetResult().IsSuccessful.Should().BeTrue();
        Types.InAssembly(assembly).That().ResideInNamespaceContaining(".Modules.").GetTypes().Should().BeEmpty();
    }

    [Fact]
    public void Sin_MongoDB_En_Hosting_Ni_Gateway_CA_055_13()
    {
        // R-07a: solo Knock.Hosting.Data (y los tres servicios que tienen base de datos) cargan el controlador de MongoDB.
        foreach (var name in new[] { _library, "Knock.Gateway" })
        {
            Assembly.Load(name).GetReferencedAssemblies().Select(a => a.Name).Should().NotContain(["MongoDB.Driver", "MongoDB.Bson", "Knock.Hosting.Data"], name);
        }

        Assembly.Load("Knock.Hosting.Data").GetReferencedAssemblies().Select(a => a.Name).Should().Contain("MongoDB.Driver");
    }

    [Fact]
    public void Hosting_Data_No_Referencia_Servicios_Ni_Contratos_CA_055_01()
    {
        // R-07a: Knock.Hosting.Data cumple R-01 a R-06 igual que Knock.Hosting.
        var references = Assembly.Load("Knock.Hosting.Data").GetReferencedAssemblies().Select(a => a.Name).ToList();

        references.Should().NotContain([.. _projects, "Knock.Contracts"]);
        Types.InAssembly(Assembly.Load("Knock.Hosting.Data")).ShouldNot().Inherit<ControllerBase>().GetResult().IsSuccessful.Should().BeTrue();
    }
}
