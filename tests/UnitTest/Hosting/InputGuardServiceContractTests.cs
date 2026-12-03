using System.Reflection;
using AwesomeAssertions;
using Knock.Hosting.Http;
using Knock.Identity.Api.Modules.Account.Dtos;
using Knock.Identity.Api.Modules.HomeAndCar.Dtos;
using Knock.Identity.Api.Modules.Panel.Controllers.V1;
using Knock.Identity.Api.Modules.Panel.Dtos;
using Knock.Identity.Api.Modules.Sesiones.Dtos;
using Xunit;

namespace Knock.UnitTest.Hosting;

/// <summary>
/// KNOCK-266: la revisión común nombra los campos como los validadores de cada servicio (CA-041-05 y CA-041-10) y no toca las credenciales opacas, cuyo
/// rechazo conserva la respuesta uniforme (SEC-016-03 y specs 015 y 033).
/// </summary>
public class InputGuardServiceContractTests
{
    private const string _hostile = "valor\0con\u0007control\u202E";

    // Los casos se enumeran por nombre (texto serializable) para que el explorador de pruebas los liste uno por uno (xUnit1045).
    private static readonly Dictionary<string, object> _credentialBodies = new(StringComparer.Ordinal)
    {
        ["renovacion"] = new RefreshRequest(_hostile),
        ["renovacion-nula"] = new RefreshRequest("\0"),
        ["canje-firebase"] = new FirebaseExchangeRequest(_hostile, "id", true, "Pixel"),
        ["celular-del-panel"] = new PanelCelularRequest(_hostile),
        ["cambio-de-celular"] = new ConfirmPhoneChangeRequest(_hostile),
        ["recuperacion-de-acceso"] = new AccessRecoveryRequest(_hostile, "+525512345678", "cliente"),
        ["eliminacion-de-cuenta"] = new DeleteAccountRequest("ELIMINAR", _hostile, "motivo"),
    };

    public static TheoryData<string> Credentials => new(_credentialBodies.Keys);

    [Fact]
    public void ABodyField_IsNamedLikeInTheValidators_CA_041_05_CA_041_10()
    {
        InputGuard.Inspect("request", new CreateItemRequest("otro", "Nombre\u0007con control")).Should().Equal("nombre");
        InputGuard.Inspect("request", new UpdateItemRequest(Nombre: "Nombre\u0007con control")).Should().Equal("nombre");
    }

    [Theory]
    [MemberData(nameof(Credentials))]
    public void AnOpaqueCredential_IsLeftToItsVerifier_SEC_016_03(string body) =>
        InputGuard.Inspect("request", _credentialBodies[body]).Should().BeEmpty();

    [Fact]
    public void TheOtherFieldsOfTheSameBody_AreStillInspected()
    {
        InputGuard.Inspect("request", new FirebaseExchangeRequest(_hostile, "id", true, _hostile)).Should().Equal("dispositivo");
        InputGuard.Inspect("request", new DeleteAccountRequest("ELIMINAR", _hostile, _hostile)).Should().Equal("motivo");
        InputGuard.Inspect("request", new AccessRecoveryRequest(_hostile, _hostile, "cliente")).Should().Equal("celularAnterior");
    }

    [Fact]
    public void ThePanelSessionHeaders_AreMarkedAsCredentials()
    {
        var headers = typeof(PanelCicloController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(method => method.GetParameters())
            .Where(parameter => parameter.ParameterType == typeof(string))
            .ToList();

        headers.Should().HaveCount(3);
        headers.Should().OnlyContain(parameter => parameter.IsDefined(typeof(OpaqueCredentialAttribute), false));
    }
}
