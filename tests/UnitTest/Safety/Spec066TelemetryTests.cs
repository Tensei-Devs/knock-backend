using System.Diagnostics;
using System.Globalization;
using AwesomeAssertions;
using Knock.Hosting.Logging;
using Knock.Identity.Api.Modules.Safety.Services;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Serilog.Parsing;
using Xunit;

namespace Knock.UnitTest.Safety;

public sealed class Spec066TelemetryTests
{
    [Theory]
    [InlineData("Microsoft.AspNetCore.Mvc.Infrastructure.ControllerActionInvoker", false)]
    [InlineData("Knock.Market.Api.Modules.Requests", true)]
    public void RedactsMvcArgumentsBeforeRenderingAndPreservesDiagnosticFields_CA_066_05(string source, bool keepsValue)
    {
        const string sampleId = "507f1f77bcf86cd799439011";
        var entry = new LogEvent(DateTimeOffset.UnixEpoch, LogEventLevel.Debug, null,
            new MessageTemplateParser().Parse("Executing with arguments ({Arguments})"),
            [
                new LogEventProperty("SourceContext", new ScalarValue(source)),
                new LogEventProperty("Arguments", new SequenceValue([new ScalarValue(sampleId)])),
            ]);

        new ScopeRequestPathEnricher().Enrich(entry, null!);
        using var json = new StringWriter(CultureInfo.InvariantCulture);
        new RedactingJsonFormatter(new RenderedCompactJsonFormatter()).Format(entry, json);
        if (keepsValue)
        {
            json.ToString().Should().Contain(sampleId);
        }
        else
        {
            json.ToString().Should().Contain(TelemetryRedactor.Placeholder).And.NotContain(sampleId);
        }
    }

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
