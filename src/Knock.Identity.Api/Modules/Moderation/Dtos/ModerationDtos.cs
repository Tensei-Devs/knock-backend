using System.ComponentModel;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Identity.Api.Modules.Moderation.Dtos;

/// <summary>Ruta con el identificador del caso (<c>ObjectId</c>) de las rutas de detalle y de decisión (spec 053, R-05).</summary>
internal sealed class ReviewRoute
{
    [FromRoute(Name = "id")]
    public string? Id { get; set; }
}

/// <summary>Filtros de fecha y paginación comunes de las colas del panel (spec 053).</summary>
internal abstract class QueueQueryBase
{
    [FromQuery(Name = "desde")]
    public DateTimeOffset? Desde { get; set; }

    [FromQuery(Name = "hasta")]
    public DateTimeOffset? Hasta { get; set; }

    [FromQuery(Name = "cursor")]
    [Description("Opaque cursor returned as nextCursor by the previous page.")]
    public string? Cursor { get; set; }

    [FromQuery(Name = "limite")]
    [Description("Page size, 1 to 50. Defaults to 20.")]
    public int Limite { get; set; } = 20;
}

/// <summary>Parámetros de <c>GET /admin/verificaciones</c> (spec 053, R-02 y R-16). Las fechas son UTC ISO 8601.</summary>
internal sealed class VerificationQueueQuery : QueueQueryBase
{
    [FromQuery(Name = "tipo")]
    [Description("identidad (default) or recuperacion.")]
    public string? Tipo { get; set; }

    [FromQuery(Name = "estado")]
    [Description("en_revision by default.")]
    public string? Estado { get; set; }

}

/// <summary>Una fila de la cola: solo identificador, tipo, estado y fecha; nunca fotos ni datos personales (R-16).</summary>
internal sealed record VerificationQueueItem(string Id, string Tipo, string Nivel, string Estado, DateTime EnviadaEn);

internal sealed record VerificationQueuePage(
    IReadOnlyList<VerificationQueueItem> Items,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NextCursor);

/// <summary>Enlace de 5 minutos a una foto (R-17): ruta firmada de <c>GET /admin/verificaciones/{id}/fotos/{tipo}</c>. Nunca se guarda, se cachea ni se registra.</summary>
internal sealed record VerificationPhotoLink(string Tipo, string Url, DateTime VenceEn);

/// <summary>Foto ya descifrada en memoria y su tipo de contenido. Nunca se escribe en disco ni en registros (spec 053, VER-06).</summary>
internal sealed record VerificationPhotoContent(byte[] Bytes, string ContentType);

/// <summary>Ruta y consulta de <c>GET /admin/verificaciones/{id}/fotos/{tipo}</c> (spec 053, VER-06): el identificador, el tipo de foto y el enlace firmado que entregó VER-04.</summary>
internal sealed class PhotoRoute
{
    [FromRoute(Name = "id")]
    public string? Id { get; set; }

    [FromRoute(Name = "tipo")]
    [Description("ine_frente, ine_reverso or selfie, as listed by the verification.")]
    public string? Tipo { get; set; }

    [FromQuery(Name = "vence")]
    [Description("Expiry of the link, in Unix seconds, as given by the verification.")]
    public long Vence { get; set; }

    [FromQuery(Name = "firma")]
    [Description("Signature of the link, as given by the verification.")]
    public string? Firma { get; set; }
}

/// <summary>Verificación de la persona técnica de un caso de recuperación: estado y fecha, nunca fotos ni biometría (spec 039, SEL-01).</summary>
internal sealed record RecoveryVerificationInfo(string Estado, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? VerificadaEn);

/// <summary>
/// Detalle de una verificación o de un caso de recuperación. Un caso de recuperación no trae fotos; trae <c>ActividadReciente</c> (sí o no, sin fechas ni dispositivos), la verificación de la persona técnica y, si espera
/// sus 24 horas, <c>EjecutaDespuesDe</c> (spec 039, SEL-01 y SEL-03).
/// </summary>
internal sealed record VerificationDetail(
    string Id,
    string Tipo,
    string Nivel,
    string Estado,
    DateTime EnviadaEn,
    IReadOnlyList<VerificationPhotoLink> Fotos,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? ActividadReciente = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RecoveryVerificationInfo? Verificacion = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? EjecutaDespuesDe = null);

/// <summary>Cuerpo de <c>POST /admin/verificaciones/{id}/decision</c> (R-08 y R-18). Ningún campo acepta el identificador de otra persona (R-23).</summary>
internal sealed class VerificationDecisionBody
{
    public const int MaxBodyBytes = 2048;

    public string? Decision { get; set; }

    public string? Motivo { get; set; }
}

internal sealed record VerificationDecisionResult(string Id, string Estado, DateTime DecididaEn);

/// <summary>Parámetros de <c>GET /admin/reportes</c> (spec 053, R-11 y R-19).</summary>
internal sealed class ReportQueueQuery : QueueQueryBase
{
    [FromQuery(Name = "gravedad")]
    public string? Gravedad { get; set; }

    [FromQuery(Name = "estado")]
    [Description("abierto and en_apelacion by default.")]
    public string? Estado { get; set; }

}

/// <summary>
/// A qué se refiere un reporte (spec 053, PAN-01; spec 043, R-20): <c>solicitud</c>, <c>visita</c> u <c>opinion</c> con su identificador, o <c>respuesta_asistente</c> sin identificador. <c>Texto</c> y <c>Funcion</c> solo van
/// en el detalle de un reporte de una respuesta del asistente (PAN-02 y PAN-04).
/// </summary>
internal sealed record ReportReferenceView(
    string Tipo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Id = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Texto = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Funcion = null);

/// <summary>La apelación de un reporte en la cola (PAN-01): de dónde viene, cómo va y cuándo se presentó; sin su texto, que solo sale en el detalle.</summary>
internal sealed record ReportAppealView(
    string Origen,
    string Estado,
    DateTime PresentadaEn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Texto = null);

/// <summary>Una fila de la cola de reportes: motivo y texto, nunca teléfono ni dirección (R-19), con su referencia y su apelación, o <see langword="null"/> si no tiene (PAN-01).</summary>
internal sealed record ReportQueueItem(
    string Id,
    string Motivo,
    string Descripcion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Gravedad,
    string Estado,
    DateTime CreadoEn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Prioridad,
    ReportReferenceView? Referencia,
    ReportAppealView? Apelacion);

/// <summary>Una imagen de evidencia del reporte: su enlace y cuándo deja de servir (PAN-02).</summary>
internal sealed record ReportEvidenceLink(string Url, DateTimeOffset VenceEn);

/// <summary>El detalle de un reporte (spec 053, PAN-02): los campos de la cola, el texto de la apelación y la evidencia con enlaces. Solo lo ve quien tiene <c>reports:resolve</c> con doble factor.</summary>
internal sealed record ReportDetail(
    string Id,
    string Motivo,
    string Descripcion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Gravedad,
    string Estado,
    DateTime CreadoEn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Prioridad,
    ReportReferenceView? Referencia,
    ReportAppealView? Apelacion,
    IReadOnlyList<ReportEvidenceLink> Evidencia);

internal sealed record ReportQueuePage(
    IReadOnlyList<ReportQueueItem> Items,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NextCursor);

/// <summary>Cuerpo de <c>POST /admin/reportes/{id}/decision</c> (R-14 y R-20).</summary>
internal sealed class ReportDecisionBody
{
    public const int MaxBodyBytes = 2048;

    public string? Gravedad { get; set; }

    public string? Motivo { get; set; }
}

internal sealed record ReportDecisionResult(string Id, string Estado, string Gravedad, string Respuesta, string Prioridad);
