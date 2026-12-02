using AwesomeAssertions;
using Knock.Identity.Api.Modules.Safety.Domain;
using Knock.Identity.Api.Modules.Safety.Dtos;
using Knock.Identity.Api.Modules.Safety.Validators;
using Xunit;

namespace Knock.UnitTest.Safety;

/// <summary>Spec 043, enmienda del 2026-12-01 (REP-IA-01): el formato de un reporte de una respuesta del asistente. Solo datos ficticios.</summary>
public sealed class Spec043RespuestaAsistenteTests
{
    private static CreateReportBody Valid(Action<CreateReportBody>? change = null)
    {
        var body = new CreateReportBody
        {
            Motivo = "ofensiva",
            Referencia = new ReportReferenceBody { Tipo = ReportReferenceKinds.AssistantResponse, Texto = "Respuesta ficticia", Funcion = "asistente" },
        };
        change?.Invoke(body);
        return body;
    }

    [Fact]
    public void A_Report_Without_Reported_Person_Description_Or_Evidence_Is_Valid_CA_043_E04() =>
        new CreateReportBodyValidator().Validate(Valid()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("ofensiva")]
    [InlineData("peligrosa")]
    [InlineData("incorrecta")]
    [InlineData("otro")]
    public void The_Four_Assistant_Reasons_Are_Valid_CA_043_E04(string reason) =>
        new CreateReportBodyValidator().Validate(Valid(b => b.Motivo = reason)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("acoso")]
    [InlineData("peligro")]
    [InlineData("")]
    [InlineData(null)]
    public void A_Person_Reason_Is_Not_Valid_For_An_Assistant_Report_CA_043_E05(string? reason) =>
        new CreateReportBodyValidator().Validate(Valid(b => b.Motivo = reason)).Errors.Should().Contain(e => e.PropertyName == "Motivo");

    [Fact]
    public void A_Reported_Person_Is_Rejected_Without_Repeating_The_Value_CA_043_E05()
    {
        var result = new CreateReportBodyValidator().Validate(Valid(b => b.ReportadoId = "7b484abb-e9e0-8104-a08d-d30ce15e8148"));

        result.Errors.Should().ContainSingle(e => e.PropertyName == "ReportadoId");
        result.Errors.Single().ErrorMessage.Should().NotContain("7b484abb");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(4000, true)]
    [InlineData(4001, false)]
    public void The_Text_Measures_From_One_To_4000_Characters_CA_043_E05(int length, bool valid) =>
        new CreateReportBodyValidator().Validate(Valid(b => b.Referencia!.Texto = new string('a', length))).IsValid.Should().Be(valid);

    [Theory]
    [InlineData("asistente", true)]
    [InlineData("resumen", true)]
    [InlineData("borrador", true)]
    [InlineData("rango", true)]
    [InlineData("bitacora", true)]
    [InlineData("sugerencia_oficio", true)]
    [InlineData("otra", false)]
    [InlineData(null, false)]
    public void The_Function_Is_One_Of_The_Six_Ai_Features_CA_043_E05(string? function, bool valid) =>
        new CreateReportBodyValidator().Validate(Valid(b => b.Referencia!.Funcion = function)).IsValid.Should().Be(valid);

    [Fact]
    public void The_Description_Is_Optional_Up_To_500_Characters_And_Evidence_And_An_Id_Do_Not_Apply_CA_043_E05()
    {
        var validator = new CreateReportBodyValidator();

        validator.Validate(Valid(b => b.Descripcion = new string('a', 500))).IsValid.Should().BeTrue();
        validator.Validate(Valid(b => b.Descripcion = new string('a', 501))).IsValid.Should().BeFalse();
        validator.Validate(Valid(b => b.Evidencia = ["507f1f77bcf86cd799439011"])).IsValid.Should().BeFalse();
        validator.Validate(Valid(b => b.Evidencia = [])).IsValid.Should().BeTrue();
        validator.Validate(Valid(b => b.Referencia!.Id = "507f1f77bcf86cd799439011")).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Person_Reports_Keep_Their_Rules_When_The_Reference_Is_Not_The_Assistant_CA_043_E04()
    {
        var body = new CreateReportBody { Motivo = "acoso", Descripcion = "Texto de al menos ocho caracteres", ReportadoId = "7b484abb-e9e0-8104-a08d-d30ce15e8148" };

        new CreateReportBodyValidator().Validate(body).IsValid.Should().BeTrue();
        new CreateReportBodyValidator().Validate(new CreateReportBody { Motivo = "ofensiva", Descripcion = body.Descripcion, ReportadoId = body.ReportadoId }).IsValid.Should().BeFalse();
    }
}
