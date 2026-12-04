extern alias messaging;
using AwesomeAssertions;
using Xunit;
using AvisoInterno = messaging::Knock.Messaging.Api.Modules.Avisos.Dtos.AvisoInterno;
using AvisoInternoValidator = messaging::Knock.Messaging.Api.Modules.Avisos.Validators.AvisoInternoValidator;
using AvisoRules = messaging::Knock.Messaging.Api.Modules.Avisos.Domain.AvisoRules;

namespace Knock.UnitTest.Messaging;

/// <summary>Spec 022 (enmienda 2026-12-03, CA-B02): aviso de seguridad al cliente por la visita bloqueada.</summary>
public sealed class Spec022AvisoVisitaBloqueadaTests
{
    private const string _resource = "507f1f77bcf86cd799439011";

    [Fact]
    public void Es_De_Seguridad_Y_La_Carga_Solo_Lleva_Identificadores_CA_022_B02()
    {
        var payload = AvisoRules.BuildPayload(AvisoRules.BlockedVisitEvent, _resource, null, Guid.NewGuid())!;

        payload["tipo"].Should().Be("seguridad");
        payload["evento"].Should().Be("visita_bloqueada");
        payload.Keys.Should().BeEquivalentTo("v", "tipo", "evento", "recurso", "aviso");
    }

    [Theory]
    [InlineData("cliente", true)]
    [InlineData("tecnico", false)]
    [InlineData(null, false)]
    public void Solo_Lo_Recibe_El_Cliente_CA_022_B02(string? rol, bool expected)
    {
        AvisoRules.RoleMatches("visita_bloqueada", rol).Should().Be(expected);
        new AvisoInternoValidator().Validate(new AvisoInterno("VisitaBloqueada:v", "visita_bloqueada", "client-user", rol, _resource, null)).IsValid.Should().Be(expected);
    }
}
