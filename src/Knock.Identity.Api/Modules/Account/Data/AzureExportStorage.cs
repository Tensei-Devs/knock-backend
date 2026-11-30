using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Knock.Identity.Api.Modules.Account.Services;

namespace Knock.Identity.Api.Modules.Account.Data;

/// <summary>
/// <see cref="IExportStorage"/> real sobre el contenedor privado <c>exportaciones</c> (spec 039, R-22). El enlace es un SAS de delegación de usuario firmado con la identidad administrada (nunca la llave de
/// la cuenta): solo lectura, de un solo blob, solo HTTPS y de 24 horas como máximo. El contenedor lo crea Terraform y su ciclo de vida borra el ZIP a los 7 días. Cualquier fallo de Azure sale como
/// <see cref="InvalidOperationException"/> sin el error original, que repite la dirección del blob (R-26). Se enciende con <c>Exportaciones:Blob:Habilitado</c> (apagado por omisión).
/// </summary>
internal sealed class AzureExportStorage(BlobServiceClient service, TimeProvider clock) : IExportStorage
{
    internal const string Container = "exportaciones";

    /// <summary>Tolerancia de reloj: el SAS empieza un minuto antes de emitirse.</summary>
    internal static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(1);

    private readonly BlobContainerClient _container = service.GetBlobContainerClient(Container);

    public Task SaveAsync(string name, byte[] zip, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(zip);
        var upload = new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = "application/zip" } };
        // Sin condiciones: la tarea es idempotente y reintentar reemplaza el mismo archivo.
        return Guard(() => _container.GetBlobClient(name).UploadAsync(BinaryData.FromBytes(zip), upload, cancellationToken));
    }

    public Task<Uri> CreateLinkAsync(string name, TimeSpan validFor, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(validFor, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(validFor, LatestExportService.LinkLifetime);
        return Guard(async () =>
        {
            var now = clock.GetUtcNow();
            var blob = _container.GetBlobClient(name);
            // La llave de delegación se pide por enlace: un SAS deja de valer cuando vence su llave y el límite de la ruta (30 por hora) hace innecesaria una caché.
            var key = await service.GetUserDelegationKeyAsync(now - ClockSkew, now + validFor, cancellationToken);
            var sas = new BlobSasBuilder(BlobSasPermissions.Read, now + validFor)
            {
                BlobContainerName = blob.BlobContainerName,
                BlobName = blob.Name,
                Resource = "b",
                Protocol = SasProtocol.Https,
                StartsOn = now - ClockSkew,
            };
            return new BlobUriBuilder(blob.Uri) { Sas = sas.ToSasQueryParameters(key.Value, blob.AccountName) }.ToUri();
        });
    }

    private static async Task<T> Guard<T>(Func<Task<T>> operation)
    {
        try
        {
            return await operation();
        }
        // AggregateException: así sale Azure.Core cuando se agotan los reintentos de red.
        catch (Exception ex) when (ex is RequestFailedException or AuthenticationFailedException or HttpRequestException or IOException or TimeoutException or AggregateException)
        {
            throw new InvalidOperationException($"The export container is unavailable ({ex.GetType().Name}).");
        }
    }
}
