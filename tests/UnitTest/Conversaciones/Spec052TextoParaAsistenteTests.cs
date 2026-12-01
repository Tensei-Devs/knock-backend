extern alias messaging;

using AwesomeAssertions;
using messaging::Knock.Messaging.Api.Modules.Conversaciones.Domain;
using Xunit;

namespace Knock.UnitTest.Conversaciones;

/// <summary>Spec 052, enmienda 2026-11-30 (R-E03 y R-E04): quién puede pedir el texto de una conversación y qué sale de él.</summary>
public sealed class Spec052TextoParaAsistenteTests
{
    [Theory]
    [InlineData("tecnico", "abierta", false, true)]
    [InlineData("cliente", "abierta", false, false)]
    [InlineData(null, "abierta", false, false)]
    [InlineData("tecnico", "cerrada", false, false)]
    [InlineData("tecnico", "abierta", true, false)]
    public void Solo_El_Tecnico_De_Una_Conversacion_Abierta_Y_Sin_Bloqueo_CA_052_E02(string? role, string state, bool blocked, bool expected) =>
        TextoParaAsistente.PuedeLeer(role, state, blocked).Should().Be(expected);

    [Fact]
    public void Sale_Sin_Datos_De_Contacto_Ni_Direccion_Del_Mas_Antiguo_Al_Mas_Reciente_CA_052_E01()
    {
        var cut = new RecorteParaAsistente();
        cut.Agregar("tecnico", "Escríbeme a juan@example.com o https://wa.me/527711234567").Should().BeTrue();
        cut.Agregar("cliente", "Mi número es 771 123 4567 y vivo en Calle Hidalgo 123").Should().BeTrue();

        var messages = cut.EnOrden();

        messages.Select(m => m.Autor).Should().Equal("cliente", "tecnico");
        string.Join(' ', messages.Select(m => m.Texto)).Should()
            .NotContain("771 123 4567").And.NotContain("Hidalgo").And.NotContain("juan@example.com").And.NotContain("wa.me");
    }

    [Fact]
    public void Solo_Los_Mas_Recientes_Que_Caben_En_4000_Caracteres_CA_052_E01()
    {
        var cut = new RecorteParaAsistente();
        for (var i = 0; i < 4; i++)
        {
            cut.Agregar("cliente", $"{i}" + new string('a', 999)).Should().BeTrue();
        }

        cut.Agregar("cliente", "b").Should().BeFalse();
        cut.Agregar("cliente", string.Empty).Should().BeFalse("después del primero que no cabe no entra ninguno más antiguo");

        cut.EnOrden().Select(m => m.Texto[0]).Should().Equal('3', '2', '1', '0');
    }
}
