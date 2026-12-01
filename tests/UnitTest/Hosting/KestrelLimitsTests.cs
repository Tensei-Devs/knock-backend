using AwesomeAssertions;
using Knock.Hosting.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Xunit;

namespace Knock.UnitTest.Hosting;

/// <summary>KNOCK-266: topes de entrada de Kestrel comunes a los tres servicios y al gateway.</summary>
public class KestrelLimitsTests
{
    [Fact]
    public void ApplyKnockLimits_SetsBodyHeaderAndRequestLineCeilings_AndHidesTheServerHeader()
    {
        var options = new KestrelServerOptions();

        options.ApplyKnockLimits();

        options.AddServerHeader.Should().BeFalse();
        options.Limits.MaxRequestBodySize.Should().Be(64 * 1024);
        options.Limits.MaxRequestHeadersTotalSize.Should().Be(16 * 1024);
        options.Limits.MaxRequestLineSize.Should().Be(4 * 1024);
    }
}
