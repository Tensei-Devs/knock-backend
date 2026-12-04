using MongoDB.Bson;

namespace Knock.Market.Api.Modules.Tecnicos;

/// <summary>Contrato público del módulo Tecnicos hacia el resto del servicio (spec 052, §8: el asistente solo atiende cuentas con perfil de técnico; spec 039: exportación y anonimización del perfil).</summary>
public interface ITecnicosApi
{
    string ModuleName { get; }

    /// <summary>Verdadero si la cuenta del <paramref name="userId"/> tiene perfil de técnico.</summary>
    Task<bool> HasProfileAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Perfil del técnico de la persona como texto JSON para su exportación (spec 039, R-22): solo campos que la persona dio, sin dirección del taller ni ubicación. <see langword="null"/> si no es técnica.</summary>
    Task<string?> ExportProfileJsonAsync(string accountSub, CancellationToken cancellationToken);

    /// <summary>
    /// Oculta y anonimiza el perfil del técnico de la persona que eliminó su cuenta y borra sus fotos de trabajos (spec 039, R-25). Conserva el identificador del perfil para no romper el historial de
    /// quien lo contrató. Repetirlo no cambia nada.
    /// </summary>
    Task AnonymizeProfileAsync(string accountSub, CancellationToken cancellationToken);

    /// <summary>Si el perfil de técnico de la persona todavía conserva datos personales (spec 039, ELI-02). No cambia nada.</summary>
    Task<bool> HasPersonalDataAsync(string accountSub, CancellationToken cancellationToken);

    /// <summary>El identificador del perfil de técnico de la persona, o <see langword="null"/> si no tiene (spec 046, PRO-D01).</summary>
    Task<string?> FindProfileIdAsync(string accountSub, CancellationToken cancellationToken);

    /// <summary>
    /// Quita el perfil profesional y conserva la cuenta (spec 046, PRO-D01): lo oculta y anonimiza, borra horarios, servicios y fotos de trabajo y permite un registro nuevo (PRO-D02). Repetirlo no cambia nada.
    /// </summary>
    Task RemoveProfileAsync(string accountSub, CancellationToken cancellationToken);

    /// <summary>
    /// Deja en el perfil las fotos de una visita que ya tienen permiso del cliente y moderación (spec 046, R-44; spec 050, VIS-11). <paramref name="urls"/> son sus direcciones públicas y
    /// <paramref name="title"/> el texto moderado, o <see langword="null"/>. Repetirlo no duplica.
    /// </summary>
    Task SaveWorkPhotosAsync(ObjectId technicianId, ObjectId visitId, IReadOnlyList<string> urls, string? title, DateTime finishedAtUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Publishing job photos is not available.");

    /// <summary>Retira del perfil y de Explorar las fotos de la visita y borra sus copias públicas. Repetirlo no cambia nada.</summary>
    Task RetractVisitPhotosAsync(ObjectId visitId, CancellationToken cancellationToken) => Task.CompletedTask;
}
