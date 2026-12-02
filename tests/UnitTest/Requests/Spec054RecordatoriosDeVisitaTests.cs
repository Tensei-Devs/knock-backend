using AwesomeAssertions;
using Knock.Market.Api.Modules.Requests.Services;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Requests;

/// <summary>Spec 054 (TAR-03) y spec 050 (REC-01): la clave de los recordatorios de visita distingue visita, fecha y hora y anticipación, y cambia al reprogramar. Solo datos ficticios.</summary>
public sealed class Spec054RecordatoriosDeVisitaTests
{
    private static readonly ObjectId _visit = ObjectId.Parse("cccccccccccccccccccccccc");

    [Fact]
    public void La_Clave_Lleva_Visita_FechaHora_Y_Horas_Y_Se_Lee_De_Vuelta_CA_054_E02()
    {
        var key = RecordatoriosDeVisita.Key(_visit, "2026-12-10", "10:00", 24);

        RecordatoriosDeVisita.TryParse(key, out var id, out var stamp, out var hours).Should().BeTrue();
        id.Should().Be(_visit);
        hours.Should().Be(24);
        stamp.Should().Be(RecordatoriosDeVisita.StampOf("2026-12-10", "10:00"));
    }

    [Fact]
    public void Reprogramar_Cambia_La_Clave_Y_Deja_Sin_Efecto_La_Anterior_CA_054_E02()
    {
        RecordatoriosDeVisita.Key(_visit, "2026-12-10", "10:00", 1).Should().NotBe(RecordatoriosDeVisita.Key(_visit, "2026-12-11", "10:00", 1));
        RecordatoriosDeVisita.Key(_visit, "2026-12-10", "10:00", 1).Should().NotBe(RecordatoriosDeVisita.Key(_visit, "2026-12-10", "10:00", 24));
        RecordatoriosDeVisita.StampOf("2026-12-10", "10:00").Should().NotBe(RecordatoriosDeVisita.StampOf("2026-12-10", "10:30"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-es-visita:202612101600:24")]
    [InlineData("cccccccccccccccccccccccc:202612101600:5")]
    [InlineData("cccccccccccccccccccccccc:202612101600")]
    public void Una_Clave_Mal_Formada_No_Se_Acepta_CA_054_E02(string key)
    {
        RecordatoriosDeVisita.TryParse(key, out _, out _, out _).Should().BeFalse();
    }
}
