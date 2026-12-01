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
    private const string _hostile = "valor\0con\u0007control‮";

    public static TheoryData<object> Credentials =>
    [
        new RefreshRequest(_hostile),
        new RefreshRequest("\0"),
        new FirebaseExchangeRequest(_hostile, "id", true, "Pixel"),
        new PanelCelularRequest(_hostile),
        new ConfirmPhoneChangeRequest(_hostile),
        new AccessRecoveryRequest(_hostile, "+525512345678", "cliente"),
        new DeleteAccountRequest("ELIMINAR", _hostile, "motivo"),
    ];

    [Fact]
    public void ABodyField_IsNamedLikeInTheValidators_CA_041_05_CA_041_10()
    {
        InputGuard.Inspect("request", new CreateItemRequest("otro", "Nombre\u0007con control")).Should().Equal("nombre");
        InputGuard.Inspect("request", new UpdateItemRequest(Nombre: "Nombre\u0007con control")).Should().Equal("nombre");
    }

    [Theory]
    [MemberData(nameof(Credentials))]
    public void AnOpaqueCredential_IsLeftToItsVerifier_SEC_016_03(object body) =>
        InputGuard.Inspect("request", body).Should().BeEmpty();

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
