using System.Diagnostics;
using AwesomeAssertions;
using Knock.Identity.Api.Modules.Safety.Services;
using Xunit;

namespace Knock.UnitTest.Safety;

public sealed class Spec066TelemetryTests
{
    [Fact]
    public void OutboundCounterpartSpanContainsOnlyTheRouteTemplate_CA_066_05()
    {
        using var source = new ActivitySource("Knock.UnitTest.Safety.Spec066");
        using var listener = new ActivityListener
        {
            ShouldListenTo = candidate => ReferenceEquals(candidate, source),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
        };
        ActivitySource.AddActivityListener(listener);
        using var counterpart = source.StartActivity("GET", ActivityKind.Client)!;
        counterpart.SetTag("url.full", "https://messaging.example.test/api/v1/interno/conversaciones/507f1f77bcf86cd799439011/contraparte");
        using var unrelated = source.StartActivity("GET", ActivityKind.Client)!;
        unrelated.SetTag("url.full", "https://messaging.example.test/health");

        using var processor = new MessagingBlockTraceRedactor();
        processor.OnEnd(counterpart);
        processor.OnEnd(unrelated);

        counterpart.GetTagItem("url.full").Should().BeNull();
        counterpart.GetTagItem("http.route").Should().Be("/api/v1/interno/conversaciones/{conversacionId}/contraparte");
        unrelated.GetTagItem("url.full").Should().Be("https://messaging.example.test/health");
    }
}
