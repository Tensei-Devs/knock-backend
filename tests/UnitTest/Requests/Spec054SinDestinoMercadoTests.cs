using AwesomeAssertions;
using Knock.Hosting.Procesos;
using Knock.Market.Api.Common.Bandeja;
using Knock.UnitTest.Hosting;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Requests;

/// <summary>Spec 054, enmienda 2026-11-29 (Mercado): la forma del evento <c>sin_destino</c> (CA-26) y su instrumento (CA-32). Solo datos ficticios.</summary>
public sealed class Spec054SinDestinoMercadoTests
{
    private static readonly DateTime _created = new(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc);

    public static TheoryData<string> SinDestino() => [.. DocumentoDeBandeja.TiposSinDestino];

    [Theory]
    [MemberData(nameof(SinDestino))]
    public void Un_Tipo_Sin_Entrega_Se_Escribe_Ya_Sin_Destino_CA_054_26(string tipo)
    {
        var id = $"{tipo}:0123456789abcdef01234567";
        var datos = new BsonDocument("visitaId", "0123456789abcdef01234567");

        var document = DocumentoDeBandeja.Nuevo(id, tipo, "0123456789abcdef01234567", datos, _created);

        document["_id"].AsString.Should().Be(id);
        document["tipo"].AsString.Should().Be(tipo);
        document["estado"].AsString.Should().Be("sin_destino");
        document["intentos"].AsInt32.Should().Be(0);
        document["creadoEn"].ToUniversalTime().Should().Be(_created);
        document["actualizadoEn"].ToUniversalTime().Should().Be(_created);
        document["limpiarEn"].ToUniversalTime().Should().Be(_created.AddDays(14));
        document["datos"].Should().Be(datos);
        document.Names.Should().NotContain(["programadaPara", "reservadaHasta", "reservaId"]);
    }

    [Theory]
    [InlineData("CotizacionEnviada")]
    [InlineData("ReporteNoTerminadoCreado")]
    [InlineData("TipoFueraDeLasListas")]
    public void Un_Tipo_Con_Entrega_O_Sin_Clasificar_Sigue_Pendiente_CA_054_26(string tipo)
    {
        var document = DocumentoDeBandeja.Nuevo($"{tipo}:x", tipo, "x", [], _created);

        document["estado"].AsString.Should().Be("pendiente", "un tipo fuera de la lista sigue pendiente y alertando (red de seguridad)");
        document["intentos"].AsInt32.Should().Be(0);
        document.Names.Should().NotContain(["limpiarEn", "actualizadoEn", "programadaPara", "reservadaHasta"]);
    }

    [Fact]
    public void El_Instrumento_Suma_Uno_Con_Proceso_Y_Tipo_Sin_Id_Ni_Carga_CA_054_32()
    {
        const string tipo = "PeriodoDeOpinionCerrado";
        using var measurements = new ProcesosMedidas();

        DocumentoDeBandeja.Escrito(tipo);

        var tags = measurements.OfType(ProcesosMetrics.NoDestinationInstrument, tipo).Should().ContainSingle().Subject;
        tags.Should().BeEquivalentTo(new Dictionary<string, object?> { ["proceso"] = "outbox", ["tipo"] = tipo }, "solo proceso y tipo: nunca el identificador, la carga ni datos personales");
        measurements.OfType(ProcesosMetrics.AlertsInstrument, tipo).Should().BeEmpty("sin_destino no genera alerta");
        measurements.OfType(ProcesosMetrics.AttemptsInstrument, tipo).Should().BeEmpty("no suma en intentos");
    }

    [Fact]
    public void Un_Tipo_Con_Entrega_No_Suma_En_El_Instrumento_CA_054_32()
    {
        const string tipo = "ReporteNoTerminadoCreado";
        using var measurements = new ProcesosMedidas();

        DocumentoDeBandeja.Escrito(tipo);

        measurements.OfType(ProcesosMetrics.NoDestinationInstrument, tipo).Should().BeEmpty();
    }
}
