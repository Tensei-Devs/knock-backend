using AwesomeAssertions;
using Knock.Market.Api.Modules.Media.Data;
using Knock.Market.Api.Modules.Media.Domain;
using Knock.Market.Api.Modules.Media.Services;
using Xunit;

namespace Knock.UnitTest.Media;

/// <summary>
/// Spec 058 y 032 (enmiendas del 2026-11-29): al eliminar la cuenta se borran sus archivos privados y sus imágenes públicas, primero los blobs y después los registros, de modo que
/// un fallo del almacenamiento deja el registro para reintentar. Almacenes en memoria; solo datos ficticios.
/// </summary>
public sealed class Spec058BorradoDeCuentaTests
{
    private const string _owner = "owner-a";
    private const string _other = "owner-b";
    private static readonly DateTimeOffset _now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Erase_DeletesQuarantineOriginalReducedAndRecord_OfThatOwnerOnly_CA_058_E01()
    {
        var harness = new Harness();
        var mine = await harness.AddPrivateAsync(_owner, ready: true);
        var foreign = await harness.AddPrivateAsync(_other, ready: true);

        await harness.Eraser.EraseAsync(_owner, CancellationToken.None);

        (await harness.Files.FindAsync(mine.Id, CancellationToken.None)).Should().BeNull();
        harness.Blobs.GetBlob(mine.QuarantineBlob).Should().BeNull();
        harness.Blobs.GetBlob(mine.OriginalBlob!).Should().BeNull();
        harness.Blobs.GetBlob(mine.ReducedBlob!).Should().BeNull();
        (await harness.Files.FindAsync(foreign.Id, CancellationToken.None)).Should().NotBeNull();
        harness.Blobs.GetBlob(foreign.ReducedBlob!).Should().NotBeNull();
    }

    [Fact]
    public async Task Erase_AlsoRemovesTheFinalBlobsOfAnUnfinishedConfirmation_CA_058_E01()
    {
        var harness = new Harness();
        var pending = await harness.AddPrivateAsync(_owner, ready: false);
        await harness.Blobs.UploadFileAsync($"{pending.BlobKey}/original.jpg", [1], ImageFormat.Jpeg, CancellationToken.None);

        await harness.Eraser.EraseAsync(_owner, CancellationToken.None);

        harness.Blobs.GetBlob(pending.QuarantineBlob).Should().BeNull();
        harness.Blobs.GetBlob($"{pending.BlobKey}/original.jpg").Should().BeNull();
    }

    [Fact]
    public async Task Erase_WalksEveryBatch_AndRepeatingItChangesNothing_CA_058_E02()
    {
        var harness = new Harness();
        var ids = new List<Guid>();
        for (var i = 0; i < 205; i++)
        {
            ids.Add((await harness.AddPrivateAsync(_owner, ready: true)).Id);
        }

        await harness.Eraser.EraseAsync(_owner, CancellationToken.None);
        await harness.Eraser.EraseAsync(_owner, CancellationToken.None);

        foreach (var id in ids)
        {
            (await harness.Files.FindAsync(id, CancellationToken.None)).Should().BeNull();
        }
    }

    [Fact]
    public async Task Erase_WhenTheStorageFails_ThrowsAndKeepsTheRecordForTheRetry_CA_058_E03()
    {
        var harness = new Harness();
        var mine = await harness.AddPrivateAsync(_owner, ready: true);
        harness.Blobs.FailDeletes = true;

        var attempt = () => harness.Eraser.EraseAsync(_owner, CancellationToken.None);

        await attempt.Should().ThrowAsync<IOException>();
        (await harness.Files.FindAsync(mine.Id, CancellationToken.None)).Should().NotBeNull();
        harness.Blobs.FailDeletes = false;
        await harness.Eraser.EraseAsync(_owner, CancellationToken.None);
        (await harness.Files.FindAsync(mine.Id, CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Erase_DeletesThePublicImagesAndTheirRecords_CA_032_E01()
    {
        var harness = new Harness();
        await harness.AddPublicAsync("1", _owner, "perfil/aaaa.jpg");
        await harness.AddPublicAsync("2", _other, "trabajo/bbbb.jpg");

        await harness.Eraser.EraseAsync(_owner, CancellationToken.None);

        harness.Public.DeletedPublic.Should().Equal("perfil/aaaa.jpg");
        harness.Public.DeletedQuarantine.Should().Equal("clave-1");
        (await harness.Uploads.FindOwnedAsync("1", _owner, CancellationToken.None)).Should().BeNull();
        (await harness.Uploads.FindOwnedAsync("2", _other, CancellationToken.None)).Should().NotBeNull();
    }

    [Fact]
    public async Task Erase_KeepsAPublicBlobThatAnotherAccountAlsoPublished_CA_032_E02()
    {
        var harness = new Harness();
        await harness.AddPublicAsync("1", _owner, "perfil/cccc.jpg");
        await harness.AddPublicAsync("2", _other, "perfil/cccc.jpg");

        await harness.Eraser.EraseAsync(_owner, CancellationToken.None);

        harness.Public.DeletedPublic.Should().BeEmpty();
        (await harness.Uploads.FindOwnedAsync("1", _owner, CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Erase_RemovesAnUploadThatWasNeverPublished_CA_032_E01()
    {
        var harness = new Harness();
        await harness.Uploads.InsertAsync(SubidaImagen.Nueva("3", "clave-3", _owner, PropositoImagen.Perfil, "image/jpeg", 10, _now.UtcDateTime), CancellationToken.None);

        await harness.Eraser.EraseAsync(_owner, CancellationToken.None);

        harness.Public.DeletedQuarantine.Should().Equal("clave-3");
        harness.Public.DeletedPublic.Should().BeEmpty();
        (await harness.Uploads.FindOwnedAsync("3", _owner, CancellationToken.None)).Should().BeNull();
    }

    private sealed class Harness
    {
        public Harness() => Eraser = new MediaAccountEraser(Files, () => Blobs, Uploads, () => Public);

        public InMemoryMediaFileStore Files { get; } = new();

        public InMemoryMediaBlobStore Blobs { get; } = new();

        public SubidasImagenMemoriaStore Uploads { get; } = new();

        public PublicStore Public { get; } = new();

        public MediaAccountEraser Eraser { get; }

        public async Task<MediaFile> AddPrivateAsync(string owner, bool ready)
        {
            var file = MediaFile.CreatePending(owner, MediaUsage.Request, "image/jpeg", 10, _now);
            file = ready ? file.MarkReady(10, 10, _now) : file;
            await Files.AddAsync(file, CancellationToken.None);
            Blobs.UploadRaw(file.QuarantineBlob, [1]);
            if (ready)
            {
                await Blobs.UploadFileAsync(file.OriginalBlob!, [1], ImageFormat.Jpeg, CancellationToken.None);
                await Blobs.UploadFileAsync(file.ReducedBlob!, [1], ImageFormat.Jpeg, CancellationToken.None);
            }

            return file;
        }

        public async Task AddPublicAsync(string id, string owner, string path)
        {
            await Uploads.InsertAsync(SubidaImagen.Nueva(id, "clave-" + id, owner, PropositoImagen.Perfil, "image/jpeg", 10, _now.UtcDateTime), CancellationToken.None);
            await Uploads.MarcarPublicadaAsync(id, "https://publico.test/imagenes-publicas/" + path, 10, 10, 10, CancellationToken.None);
        }
    }

    private sealed class PublicStore : IAlmacenBlob
    {
        public List<string> DeletedPublic { get; } = [];

        public List<string> DeletedQuarantine { get; } = [];

        public Task<EnlaceSubida> CrearEnlaceSubidaAsync(string nombreBlob, string tipoContenido, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<PropiedadesBlob?> ObtenerPropiedadesAsync(string nombreBlob, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<byte[]?> DescargarAsync(string nombreBlob, PropiedadesBlob esperado, int maximoBytes, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> PublicarAsync(string ruta, byte[] bytes, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task BorrarPublicadaAsync(string ruta, CancellationToken cancellationToken)
        {
            DeletedPublic.Add(ruta);
            return Task.CompletedTask;
        }

        public Task BorrarCuarentenaAsync(string nombreBlob, CancellationToken cancellationToken)
        {
            DeletedQuarantine.Add(nombreBlob);
            return Task.CompletedTask;
        }
    }
}
