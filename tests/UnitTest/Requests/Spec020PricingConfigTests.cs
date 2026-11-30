using AwesomeAssertions;
using Knock.Market.Api.Common.Errors;
using Knock.Market.Api.Modules.Requests;
using Knock.Market.Api.Modules.Requests.Domain;
using Knock.Market.Api.Modules.Requests.Validators;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Xunit;

namespace Knock.UnitTest.Requests;

/// <summary>
/// Spec 020, R-13 y R-14: los montos de una cotización se limitan con <c>Requests:Pricing</c> (de 1 a 200000 por omisión, los valores vigentes) y no con constantes del
/// código; la configuración inválida impide arrancar y los motivos de error muestran los valores configurados.
/// </summary>
public sealed class Spec020PricingConfigTests
{
    private static readonly DateOnly _created = new(2026, 11, 29);

    [Fact]
    public void Defaults_KeepTheCurrentValues_R_13()
    {
        var options = new QuotePricingOptions();

        options.MinAmount.Should().Be(1);
        options.MaxAmount.Should().Be(200_000);
        options.VisitFeeMin.Should().Be(100);
        options.VisitFeeMax.Should().Be(250);
        options.IsValid().Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 200_000, false)]
    [InlineData(-1, 200_000, false)]
    [InlineData(200_000, 1, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, -1, false)]
    [InlineData(1, 200_000, true)]
    public void AmountsMustBePositiveAndOrdered_R_13(int min, int max, bool valid) =>
        new QuotePricingOptions { MinAmount = min, MaxAmount = max }.IsValid().Should().Be(valid);

    [Theory]
    [InlineData(0, 250, false)]
    [InlineData(100, 0, false)]
    [InlineData(250, 100, false)]
    [InlineData(100, 250, true)]
    public void VisitFeeBoundsMustBePositiveAndOrdered_R_14(int min, int max, bool valid) =>
        new QuotePricingOptions { VisitFeeMin = min, VisitFeeMax = max }.IsValid().Should().Be(valid);

    [Theory]
    [InlineData(49, false)]
    [InlineData(50, true)]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    public void FixedAmountBoundsComeFromConfiguration_R_13(int price, bool accepted)
    {
        var options = new QuotePricingOptions { MinAmount = 50, MaxAmount = 1000 };
        var act = () => QuotePricing.Calculate(PriceType.Fijo, "ele", price, null, null, options);

        if (accepted)
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<DomainException>().Which.Kind.Should().Be(DomainErrorKind.Unprocessable);
        }
    }

    [Theory]
    [InlineData(49, 1000)]
    [InlineData(50, 1001)]
    public void RangeAmountBoundsComeFromConfiguration_R_13(int min, int max)
    {
        var options = new QuotePricingOptions { MinAmount = 50, MaxAmount = 1000 };
        var act = () => QuotePricing.Calculate(PriceType.Rango, "ele", null, min, max, options);

        act.Should().Throw<DomainException>().Which.Kind.Should().Be(DomainErrorKind.Unprocessable);
    }

    [Fact]
    public void OutOfRangeMessageShowsTheConfiguredBounds_R_13()
    {
        var @default = Capture(() => QuotePricing.Calculate(PriceType.Fijo, "ele", 200_001, null, null, new QuotePricingOptions()));
        var configured = Capture(() => QuotePricing.Calculate(PriceType.Fijo, "ele", 200_001, null, null, new QuotePricingOptions { MinAmount = 50, MaxAmount = 1000 }));

        @default.Message.Should().Contain("between 1 and 200000");
        configured.Message.Should().Contain("between 50 and 1000");
    }

    [Theory]
    [InlineData(49, "Precio")]
    [InlineData(50)]
    [InlineData(1000)]
    [InlineData(1001, "Precio")]
    public void QuoteValidatorUsesTheConfiguredAmountBounds_R_13(int price, params string[] fields)
    {
        var options = new QuotePricingOptions { MinAmount = 50, MaxAmount = 1000 };
        var input = new QuoteValidationInput("fijo", price, null, null, _created, "00:00", null, _created);

        var failures = new QuoteValidator(Options.Create(options)).Validate(input).Errors.Select(x => x.PropertyName).ToArray();

        failures.Should().Equal(fields);
    }

    [Fact]
    public void QuoteValidatorMessageShowsTheConfiguredBounds_R_13()
    {
        var options = new QuotePricingOptions { MinAmount = 50, MaxAmount = 1000 };
        var input = new QuoteValidationInput("rango", null, 49, 2000, _created, "00:00", null, _created);

        var reasons = new QuoteValidator(Options.Create(options)).Validate(input).Errors.Select(x => x.ErrorMessage).ToArray();

        reasons.Should().ContainMatch("*between 50 and 1000*");
    }

    [Theory]
    [InlineData("MinAmount", "0")]
    [InlineData("MinAmount", "-3")]
    [InlineData("MaxAmount", "0")]
    [InlineData("MaxAmount", "-5")]
    [InlineData("VisitFeeMin", "0")]
    [InlineData("VisitFeeMax", "-1")]
    public async Task InvalidPricing_PreventsHostStartup_R_13(string key, string value)
    {
        using var host = CreateHost(new Dictionary<string, string?> { [$"Requests:Pricing:{key}"] = value });

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public async Task InvertedAmountBounds_PreventHostStartup_R_13()
    {
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["Requests:Pricing:MinAmount"] = "300000",
            ["Requests:Pricing:MaxAmount"] = "1",
        });

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public async Task CustomBounds_StartAndBind_R_13()
    {
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["Requests:Pricing:MinAmount"] = "10",
            ["Requests:Pricing:MaxAmount"] = "300000",
        });
        await host.StartAsync();
        var options = host.Services.GetRequiredService<IOptions<QuotePricingOptions>>().Value;

        options.MinAmount.Should().Be(10);
        options.MaxAmount.Should().Be(300000);
        await host.StopAsync();
    }

    private static DomainException Capture(Func<QuoteCap> act) =>
        act.Should().Throw<DomainException>().Which;

    private static IHost CreateHost(Dictionary<string, string?> values)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Configuration.AddInMemoryCollection(values);
        builder.Services.AddSingleton<IMongoClient>(_ => throw new InvalidOperationException("MongoDB should not be accessed."));
        builder.Services.AddRequestsModule();
        return builder.Build();
    }
}
