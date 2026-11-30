using System.Net;
using System.Security.Cryptography;
using System.Web;
using AwesomeAssertions;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using Knock.Identity.Api.Modules.Account;
using Knock.Identity.Api.Modules.Account.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>
/// Spec 039, R-22 y CA-35: el almacén real del contenedor privado <c>exportaciones</c> detrás de <c>Exportaciones:Blob:Habilitado</c> (apagado). El SDK corre contra un transporte en memoria con una
/// llave de delegación sintética generada en cada ejecución; no hay red ni cuenta real.
/// </summary>
public sealed class Spec039ExportStorageTests
{
    private const string _account = "https://cuenta.blob.example.test";
    private const string _blob = "665f1b2c3d4e5f6071829304-1764000000.zip";
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan _day = TimeSpan.FromHours(24);

    private sealed class FakeCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) => new("synthetic", DateTimeOffset.MaxValue);

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) => new(GetToken(requestContext, cancellationToken));
    }

    private sealed record Sent(HttpMethod Method, Uri Url, string? ContentType, bool IfNoneMatch, byte[] Body);

    private sealed class FakeAzure(HttpStatusCode? failWith = null, bool networkDown = false) : HttpMessageHandler
    {
        public List<Sent> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            var contentType = request.Headers.TryGetValues("x-ms-blob-content-type", out var values) ? values.Single() : null;
            Requests.Add(new Sent(request.Method, request.RequestUri!, contentType, request.Headers.Contains("If-None-Match"), body));
            if (networkDown)
            {
                throw new HttpRequestException($"cannot reach {request.RequestUri}");
            }

            if (failWith is { } status)
            {
                return new HttpResponseMessage(status);
            }

            if (request.RequestUri!.Query.Contains("comp=userdelegationkey", StringComparison.Ordinal))
            {
                var xml = $"<?xml version=\"1.0\" encoding=\"utf-8\"?><UserDelegationKey><SignedOid>{Guid.NewGuid()}</SignedOid><SignedTid>{Guid.NewGuid()}</SignedTid>"
                    + "<SignedStart>2026-11-30T09:59:00Z</SignedStart><SignedExpiry>2026-12-01T10:00:00Z</SignedExpiry><SignedService>b</SignedService><SignedVersion>2024-11-04</SignedVersion>"
                    + $"<Value>{Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))}</Value></UserDelegationKey>";
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(xml, System.Text.Encoding.UTF8, "application/xml") };
            }

            var created = new HttpResponseMessage(HttpStatusCode.Created) { Content = new ByteArrayContent([]) };
            created.Headers.TryAddWithoutValidation("ETag", "\"1\"");
            created.Content.Headers.TryAddWithoutValidation("Last-Modified", "Mon, 30 Nov 2026 10:00:00 GMT");
            return created;
        }
    }

    private static AzureExportStorage Store(FakeAzure azure, int retries = 0)
    {
        var options = new BlobClientOptions { Transport = new HttpClientTransport(azure) };
        options.Retry.MaxRetries = retries;
        options.Retry.Delay = TimeSpan.FromMilliseconds(1);
        options.Retry.MaxDelay = TimeSpan.FromMilliseconds(1);
        return new AzureExportStorage(new BlobServiceClient(new Uri(_account), new FakeCredential(), options), new Spec039Clock(_now));
    }

    private static ServiceProvider Build(Dictionary<string, string?> values)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<TokenCredential>(new FakeCredential());
        services.AddExportStorage();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void SwitchOff_ByDefault_KeepsTheClosedFailingStorage_CA_039_35()
    {
        using var provider = Build([]);

        provider.GetRequiredService<IExportStorage>().Should().BeOfType<UnavailableExportStorage>();
        provider.GetRequiredService<IOptions<ExportBlobOptions>>().Value.Habilitado.Should().BeFalse();
    }

    [Fact]
    public void SwitchOn_WithAnHttpsAccount_UsesTheAzureStorage_CA_039_35()
    {
        using var provider = Build(new() { ["Exportaciones:Blob:Habilitado"] = "true", ["Exportaciones:Blob:CuentaUrl"] = _account });

        provider.GetRequiredService<IExportStorage>().Should().BeOfType<AzureExportStorage>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("cuenta")]
    [InlineData("http://cuenta.blob.example.test")]
    public void SwitchOn_WithoutAnHttpsAccount_IsRejected_CA_039_35(string account)
    {
        using var provider = Build(new() { ["Exportaciones:Blob:Habilitado"] = "true", ["Exportaciones:Blob:CuentaUrl"] = account });

        var act = () => provider.GetRequiredService<IOptions<ExportBlobOptions>>().Value;

        act.Should().Throw<OptionsValidationException>();
    }

    [Fact]
    public async Task Save_UploadsTheZipToThePrivateExportsContainerAndReplacesAPreviousOne_CA_039_35()
    {
        using var azure = new FakeAzure();
        byte[] zip = [80, 75, 3, 4];

        await Store(azure).SaveAsync(_blob, zip, CancellationToken.None);

        var sent = azure.Requests.Should().ContainSingle().Which;
        sent.Method.Should().Be(HttpMethod.Put);
        sent.Url.AbsolutePath.Should().Be($"/exportaciones/{_blob}");
        sent.ContentType.Should().Be("application/zip");
        sent.IfNoneMatch.Should().BeFalse("la tarea es idempotente: reintentar sobrescribe el mismo archivo");
        sent.Body.Should().Equal(zip);
    }

    [Fact]
    public async Task Link_IsAReadOnlyUserDelegationSasOfOneBlobFor24Hours_CA_039_35()
    {
        using var azure = new FakeAzure();

        var link = await Store(azure).CreateLinkAsync(_blob, _day, CancellationToken.None);

        azure.Requests.Should().ContainSingle().Which.Url.Query.Should().Contain("comp=userdelegationkey", "la firma usa la identidad administrada, nunca la llave de la cuenta");
        var query = HttpUtility.ParseQueryString(link.Query);
        link.Scheme.Should().Be("https");
        link.AbsolutePath.Should().Be($"/exportaciones/{_blob}");
        query["sp"].Should().Be("r");
        query["sr"].Should().Be("b");
        query["spr"].Should().Be("https");
        query["skoid"].Should().NotBeNullOrEmpty();
        DateTimeOffset.Parse(query["se"]!, System.Globalization.CultureInfo.InvariantCulture).Should().Be(_now + _day);
        DateTimeOffset.Parse(query["st"]!, System.Globalization.CultureInfo.InvariantCulture).Should().Be(_now - AzureExportStorage.ClockSkew);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData((24 * 60) + 1)]
    public async Task Link_NeverLivesMoreThan24HoursNorIsBornExpired_CA_039_35(int minutes)
    {
        using var azure = new FakeAzure();

        var act = () => Store(azure).CreateLinkAsync(_blob, TimeSpan.FromMinutes(minutes), CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        azure.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, false, 0)]
    [InlineData(HttpStatusCode.NotFound, false, 0)]
    [InlineData(null, true, 0)]
    [InlineData(null, true, 1)]
    public async Task AnAzureFailure_FailsClosedWithoutRepeatingTheBlobNorTheAddress_CA_039_35(HttpStatusCode? status, bool networkDown, int retries)
    {
        using var azure = new FakeAzure(status, networkDown);
        var store = Store(azure, retries);
        Func<Task>[] operations =
        [
            () => store.SaveAsync(_blob, [1], CancellationToken.None),
            () => store.CreateLinkAsync(_blob, _day, CancellationToken.None),
        ];

        foreach (var operation in operations)
        {
            var thrown = (await operation.Should().ThrowAsync<InvalidOperationException>()).Which;
            thrown.InnerException.Should().BeNull("el error del SDK repite la dirección del blob y acabaría en los registros (R-26)");
            thrown.Message.Should().NotContain(_blob).And.NotContain("example.test");
        }
    }
}
