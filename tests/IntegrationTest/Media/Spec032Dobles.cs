extern alias MarketApi;

using Knock.Contracts.Moderation;
using MarketApi::Knock.Market.Api.Modules.Media.Data;
using MarketApi::Knock.Market.Api.Modules.Media.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SkiaSharp;

namespace Knock.IntegrationTest.Media;

/// <summary>Dobles compartidos por las pruebas de la spec 032 que corren sin contenedores: un moderador que siempre permite y un almacenamiento en memoria.</summary>
internal static class Spec032Dobles
{
    internal static void Registrar(IServiceCollection services, byte[]? subido, string firma)
    {
        var reloj = TimeProvider.System;
        services.RemoveAll<IContentModerator>();
        services.AddSingleton<IContentModerator>(new ModeradorQuePermite());
        services.AddSingleton<IAlmacenBlob>(new AlmacenDoble(subido, firma));
        services.AddSingleton<ISubidasImagenStore>(new SubidasImagenMemoriaStore());
        services.AddSingleton(new LimitesImagen(new ContadorVentanaMemoria(reloj), new ContadorVentanaMemoria(reloj)));
    }

    internal static byte[] Jpeg()
    {
        using var bitmap = new SKBitmap(200, 100);
        bitmap.Erase(SKColors.Red);
        using var imagen = SKImage.FromBitmap(bitmap);
        using var datos = imagen.Encode(SKEncodedImageFormat.Jpeg, 90);
        return datos.ToArray();
    }

    internal sealed class ModeradorQuePermite : IContentModerator
    {
        public Task<ModerationResult> ReviewTextAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult(new ModerationResult(ModerationOutcome.Allowed));

        public Task<ModerationResult> ReviewImageAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken) =>
            Task.FromResult(new ModerationResult(ModerationOutcome.Allowed));
    }

    internal sealed class AlmacenDoble(byte[]? subido, string firma) : IAlmacenBlob
    {
        public Task<EnlaceSubida> CrearEnlaceSubidaAsync(string nombreBlob, string tipoContenido, CancellationToken cancellationToken) =>
            Task.FromResult(new EnlaceSubida(
                new Uri($"https://stprueba.blob.core.windows.net/imagenes-cuarentena/{nombreBlob}?sp=cw&{firma}"),
                DateTimeOffset.UtcNow.AddMinutes(5),
                new Dictionary<string, string> { ["x-ms-blob-type"] = "BlockBlob", ["Content-Type"] = tipoContenido }));

        public Task<PropiedadesBlob?> ObtenerPropiedadesAsync(string nombreBlob, CancellationToken cancellationToken) =>
            Task.FromResult(subido is null ? null : new PropiedadesBlob(subido.Length, "etag"));

        public Task<byte[]?> DescargarAsync(string nombreBlob, PropiedadesBlob esperado, int maximoBytes, CancellationToken cancellationToken) => Task.FromResult(subido);

        public Task<bool> PublicarAsync(string ruta, byte[] bytes, CancellationToken cancellationToken) => Task.FromResult(true);

        public Task BorrarCuarentenaAsync(string nombreBlob, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BorrarPublicadaAsync(string ruta, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
