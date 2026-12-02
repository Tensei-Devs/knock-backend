using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace Knock.Identity.Api.Modules.Safety.Dtos;

/// <summary>Cuerpo de <c>POST /suspension/apelacion</c> (spec 060, R-03): <c>texto</c> de 8 a 500 caracteres.</summary>
internal sealed class SuspensionAppealBody
{
    /// <summary>Límite del cuerpo: 2 KiB (R-07).</summary>
    public const int MaxBodyBytes = 2048;

    public string? Texto { get; set; }
}

/// <summary>La apelación tal como la ve la persona (spec 060, R-09): estado y fechas, nunca el texto de la revisión ni quién resolvió.</summary>
internal sealed record SuspensionAppealView(
    string Estado,
    DateTime PresentadaEn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? ResueltaEn);

/// <summary>Cuerpo de <c>POST /admin/apelaciones/{id}/resolucion</c> (spec 060, §5).</summary>
internal sealed class AppealResolutionBody
{
    public const int MaxBodyBytes = 1024;

    public string? Decision { get; set; }
}

/// <summary>Lo que responde la resolución: el reporte, su estado y la decisión tomada.</summary>
internal sealed record AppealResolutionResult(string Id, string Estado, string Decision);

/// <summary>Parámetros de <c>GET /admin/apelaciones</c> (spec 060, APE-01): <c>estado</c> (<c>pendiente</c> por omisión, <c>aceptada</c> o <c>rechazada</c>), <c>limite</c> de 1 a 50 (20 por omisión) y el cursor de la página anterior.</summary>
internal sealed class AppealQueueQuery
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;

    [FromQuery(Name = "estado")]
    [System.ComponentModel.Description("pendiente (default), aceptada or rechazada.")]
    public string? Estado { get; set; }

    [FromQuery(Name = "cursor")]
    [System.ComponentModel.Description("Opaque cursor returned as nextCursor by the previous page.")]
    public string? Cursor { get; set; }

    [FromQuery(Name = "limite")]
    [System.ComponentModel.Description("Page size, 1 to 50. Defaults to 20.")]
    public int Limite { get; set; } = DefaultLimit;
}

/// <summary>
/// Una apelación de suspensión en la lista del panel (spec 060, APE-01): el identificador del reporte, cómo va y cuándo se presentó y se resolvió. <c>MismaPersona</c> es la marca de R-05, que se guarda al resolver:
/// una apelación pendiente trae <c>false</c>. Nunca lleva el texto de la apelación ni del reporte, ni datos de la persona.
/// </summary>
internal sealed record AppealQueueItem(
    string Id,
    string Estado,
    DateTime PresentadaEn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? ResueltaEn,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Gravedad,
    bool MismaPersona);

internal sealed record AppealQueuePage(
    IReadOnlyList<AppealQueueItem> Items,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NextCursor);
