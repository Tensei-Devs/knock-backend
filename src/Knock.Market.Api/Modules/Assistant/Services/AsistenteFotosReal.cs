using Knock.Market.Api.Modules.Media;

namespace Knock.Market.Api.Modules.Assistant.Services;

/// <summary>
/// Origen real de las fotos (spec 024, R-04): la versión reducida y sin metadatos que da <see cref="IMediaApi"/>, solo si el archivo es <c>uso = solicitud</c>, está listo y es de la misma persona.
/// Ningún enlace firmado sale del servidor. Si el almacén falla, la foto se rechaza y se responde con la plantilla (nunca un 500). Solo se registra con el asistente encendido.
/// </summary>
internal sealed partial class AsistenteFotosReal(IMediaApi media, ILogger<AsistenteFotosReal> logger) : IAiImageSource
{
    private const string _use = "solicitud";

    public async Task<byte[]?> GetReducedImageAsync(Guid fileId, string ownerId, CancellationToken cancellationToken)
    {
        try
        {
            return await media.ReadReducedPhotoAsync(fileId, ownerId, _use, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Solo el tipo de fallo: ni el identificador del archivo ni la persona.
            LogReadFailed(logger, exception.GetType().Name);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read the photo for the assistant ({ErrorType}).")]
    private static partial void LogReadFailed(ILogger logger, string errorType);
}
