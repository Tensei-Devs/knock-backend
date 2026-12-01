using System.Text;
using AwesomeAssertions;
using Knock.Hosting.Http;
using Knock.Hosting.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Knock.UnitTest.Hosting;

/// <summary>
/// KNOCK-266: el filtro común de entradas rechaza con 422 cualquier texto con NUL o control y cualquier clave <c>$</c>, antes de ejecutar la acción, y el cuerpo del
/// error nunca repite el valor recibido (se usa un valor largo y único: una cadena corta aparecería por azar en un identificador de traza).
/// </summary>
public class ValidationFilterGuardTests
{
    private const string _unique = "valor-unico-d41c8cd98f00b204e9800998-no-debe-repetirse";

    private sealed record Body(string? Texto, Dictionary<string, string>? Extra = null);

    public static TheoryData<string?> Codes => [null, "validation_failed"];

    [Theory]
    [MemberData(nameof(Codes))]
    public async Task Nul_InABodyField_Gives422WithoutRunningTheActionNorEchoingTheValue(string? code)
    {
        var (status, body, ran) = await Run(code, ("body", new Body(_unique + "\0")));

        status.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ran.Should().BeFalse();
        body.Should().Contain("\"texto\"").And.NotContain(_unique);
        (body.Contains("validation_failed", StringComparison.Ordinal)).Should().Be(code is not null);
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public async Task OperatorKey_InABody_Gives422(string? code)
    {
        var (status, body, ran) = await Run(code, ("body", new Body("ok", new Dictionary<string, string> { ["$ne"] = _unique })));

        status.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ran.Should().BeFalse();
        body.Should().NotContain(_unique);
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public async Task ControlCharacter_InARouteOrHeaderString_Gives422(string? code)
    {
        var (status, body, ran) = await Run(code, ("id", _unique + "\u001B"));

        status.Should().Be(StatusCodes.Status422UnprocessableEntity);
        ran.Should().BeFalse();
        body.Should().NotContain(_unique);
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public async Task OrdinaryTextWithEmojisAndAttackStrings_RunsTheAction(string? code)
    {
        var (_, _, ran) = await Run(code, ("body", new Body("<script>x</script> \U0001F600 {\"$ne\":null} ../../x")), ("id", "65a1b2c3d4e5f60718293a4b"));

        ran.Should().BeTrue();
    }

    [Fact]
    public async Task AParameterMarkedAsCredential_IsNotInspected()
    {
        var parameter = ((Action<string>)Credential).Method.GetParameters()[0];
        var descriptor = new ControllerActionDescriptor { Parameters = [new ControllerParameterDescriptor { Name = "origin", ParameterInfo = parameter }] };

        var (_, _, ran) = await Run(null, descriptor, ("origin", _unique + "\u001B"));

        ran.Should().BeTrue();
    }

    private static void Credential([OpaqueCredential] string origin) => _ = origin;

    private static Task<(int Status, string Body, bool Ran)> Run(string? code, params (string Name, object Value)[] arguments) =>
        Run(code, new ControllerActionDescriptor { Parameters = [] }, arguments);

    private static async Task<(int Status, string Body, bool Ran)> Run(string? code, ControllerActionDescriptor descriptor, params (string Name, object Value)[] arguments)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails();
        await using var provider = services.BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = provider };
        http.Response.Body = new MemoryStream();
        var actionContext = new ActionContext(http, new RouteData(), descriptor);
        var executing = new ActionExecutingContext(actionContext, [], arguments.ToDictionary(a => a.Name, a => (object?)a.Value), new object());
        var ran = false;

        Task<ActionExecutedContext> Next()
        {
            ran = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, [], new object()));
        }

        await new InputGuardFilter(code).OnActionExecutionAsync(executing, Next);

        http.Response.Body.Position = 0;
        using var reader = new StreamReader(http.Response.Body, Encoding.UTF8, leaveOpen: true);
        var text = await reader.ReadToEndAsync();
        return (http.Response.StatusCode, text, ran);
    }
}
