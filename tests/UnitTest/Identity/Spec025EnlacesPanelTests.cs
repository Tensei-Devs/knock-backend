using AwesomeAssertions;
using Knock.Identity.Api.Modules.Moderation.Dtos;
using Knock.Identity.Api.Modules.Moderation.Services;
using Knock.Identity.Api.Modules.Trust.Crypto;
using Knock.Identity.Api.Modules.Trust.Services;
using Knock.Identity.Api.Modules.Trust.Storage;
using MongoDB.Bson;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>Spec 025 T-04 y spec 053 VER-04: los enlaces de lectura del panel y el borrado de blobs salen del almacén de fotos privado.</summary>
public sealed class Spec025EnlacesPanelTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);

    private static (FotoVerificacionStore Store, Spec025FotosTests.MemoryBlobs Blobs) Create()
    {
        var blobs = new Spec025FotosTests.MemoryBlobs();
        return (new FotoVerificacionStore(blobs, new CifradoDeVerificacion(new Spec025CurpTests.FakeWrapper()), new Spec025ServicioTests.FixedClock(_now)), blobs);
    }

    private sealed class FixedKeys(WrappedVerificationKey? key) : IWrappedKeyLookup
    {
        public Task<WrappedVerificationKey?> FindWrappedKeyAsync(ObjectId id, CancellationToken cancellationToken) => Task.FromResult(key);
    }

    private static async Task<(TrustVerificationPhotoReader Reader, ObjectId Id, byte[] Photo)> ReaderWithPhotoAsync(byte[] photo, bool withKey = true)
    {
        var blobs = new Spec025FotosTests.MemoryBlobs();
        var crypto = new CifradoDeVerificacion(new Spec025CurpTests.FakeWrapper());
        var (dataKey, wrapped) = await crypto.CreateKeyAsync(CancellationToken.None);
        var id = ObjectId.GenerateNewId();
        blobs.Final[$"{id}/selfie"] = CifradoDeVerificacion.Encrypt(dataKey, photo, FotoVerificacionStore.ContextOf(id, "selfie"));
        dataKey.Dispose();
        var reader = new TrustVerificationPhotoReader(new FotoVerificacionStore(blobs, crypto, new Spec025ServicioTests.FixedClock(_now)), new FixedKeys(withKey ? wrapped : null));
        return (reader, id, photo);
    }

    [Fact]
    public async Task Entrega_La_Foto_Descifrada_Con_Su_Tipo_De_Contenido_CA_053_F01()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 9];
        var (jpegReader, jpegId, _) = await ReaderWithPhotoAsync(jpeg);
        var (pngReader, pngId, _) = await ReaderWithPhotoAsync(png);

        var asJpeg = await jpegReader.ReadAsync(jpegId.ToString(), "selfie", CancellationToken.None);
        var asPng = await pngReader.ReadAsync(pngId.ToString(), "selfie", CancellationToken.None);

        asJpeg!.ContentType.Should().Be("image/jpeg");
        asJpeg.Bytes.Should().Equal(jpeg);
        asPng!.ContentType.Should().Be("image/png");
        asPng.Bytes.Should().Equal(png);
    }

    [Fact]
    public async Task Sin_Llave_O_Sin_Archivo_O_Con_Id_Ilegible_No_Hay_Foto_CA_053_F05()
    {
        var (withoutKey, id, _) = await ReaderWithPhotoAsync([0xFF, 0xD8, 0xFF, 1], withKey: false);
        var (reader, otherId, _) = await ReaderWithPhotoAsync([0xFF, 0xD8, 0xFF, 1]);

        (await withoutKey.ReadAsync(id.ToString(), "selfie", CancellationToken.None)).Should().BeNull("la llave se destruyó al decidir");
        (await reader.ReadAsync(otherId.ToString(), "ine_frente", CancellationToken.None)).Should().BeNull();
        (await reader.ReadAsync("no-es-un-id", "selfie", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Un_Archivo_Que_No_Se_Descifra_Responde_503_Sin_Detalle_CA_053_F08()
    {
        var (store, blobs) = Create();
        var crypto = new CifradoDeVerificacion(new Spec025CurpTests.FakeWrapper());
        var (dataKey, wrapped) = await crypto.CreateKeyAsync(CancellationToken.None);
        dataKey.Dispose();
        var id = ObjectId.GenerateNewId();
        blobs.Final[$"{id}/selfie"] = [1, 2, 3, 4];

        var act = () => new TrustVerificationPhotoReader(store, new FixedKeys(wrapped)).ReadAsync(id.ToString(), "selfie", CancellationToken.None);

        var error = (await act.Should().ThrowAsync<Knock.Identity.Api.Common.Errors.DomainException>()).Which;
        error.Code.Should().Be("verification_storage_unavailable");
        error.Message.Should().NotContain(id.ToString());
    }

    [Fact]
    public async Task El_Purgador_Borra_Los_Tres_Tipos_Y_Es_Idempotente()
    {
        var (store, blobs) = Create();
        var id = ObjectId.GenerateNewId();
        blobs.Final[$"{id}/selfie"] = [1];
        blobs.Quarantine[$"{id}/ine_reverso"] = [1];
        var purger = new TrustVerificationBlobPurger(store);
        await purger.PurgeBlobsAsync(id.ToString(), CancellationToken.None);
        await purger.PurgeBlobsAsync(id.ToString(), CancellationToken.None);
        await purger.PurgeBlobsAsync("no-es-un-id", CancellationToken.None);
        blobs.Final.Should().BeEmpty();
        blobs.Quarantine.Should().BeEmpty();
    }

    [Fact]
    public async Task Sin_Almacenamiento_Configurado_El_Purgador_No_Falla_Y_Los_Enlaces_Si_TC_068_11()
    {
        var store = new FotoVerificacionStore(new UnavailableVerificationBlobStore(), new CifradoDeVerificacion(new Spec025CurpTests.FakeWrapper()), new Spec025ServicioTests.FixedClock(_now));
        var id = ObjectId.GenerateNewId();
        await new TrustVerificationBlobPurger(store).PurgeBlobsAsync(id.ToString(), CancellationToken.None);
        var read = () => new TrustVerificationPhotoReader(store, new FixedKeys(new WrappedVerificationKey("x", "k"))).ReadAsync(id.ToString(), "selfie", CancellationToken.None);
        await read.Should().ThrowAsync<Knock.Identity.Api.Common.Errors.DomainException>();
    }
}
