using AwesomeAssertions;
using Knock.Market.Api.Modules.Requests;
using Knock.Market.Api.Modules.Requests.Domain;
using Knock.Market.Api.Modules.Requests.Dtos;
using Knock.Market.Api.Modules.Requests.Validators;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Xunit;

namespace Knock.UnitTest.Requests;

/// <summary>
/// Spec 049, R-08, R-13 y R-15: el precio de la cotización final (1 a 2000000 por omisión), el monto del ajuste y su aumento mínimo sobre el tope (100) salen de
/// <c>Requests:FinalQuote</c> y no de constantes del código; la configuración inválida impide arrancar y los motivos muestran los valores configurados.
/// </summary>
public sealed class Spec049FinalQuoteConfigTests
{
    private const string _description = "Cambio de la llave completa y sellado de la conexion";
    private const string _reason = "Hubo que reemplazar tambien la manguera";

    [Fact]
    public void Defaults_KeepTheCurrentValues_R_13()
    {
        var options = new FinalQuoteOptions();

        options.MinPrice.Should().Be(1);
        options.MaxPrice.Should().Be(2_000_000);
        options.MinRaise.Should().Be(100);
        options.IsValid().Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 2_000_000, 100, false)]
    [InlineData(-1, 2_000_000, 100, false)]
    [InlineData(2_000_000, 1, 100, false)]
    [InlineData(1, 0, 100, false)]
    [InlineData(1, 2_000_000, 0, false)]
    [InlineData(1, 2_000_000, -5, false)]
    [InlineData(1, 2_000_000, 100, true)]
    public void ValuesMustBePositiveAndOrdered_R_08(int min, int max, int raise, bool valid) =>
        new FinalQuoteOptions { MinPrice = min, MaxPrice = max, MinRaise = raise }.IsValid().Should().Be(valid);

    [Theory]
    [InlineData(499, false)]
    [InlineData(500, true)]
    [InlineData(10_000, true)]
    [InlineData(10_001, false)]
    public void FinalQuotePriceBoundsComeFromConfiguration_R_13(int price, bool valid)
    {
        var options = Options.Create(new FinalQuoteOptions { MinPrice = 500, MaxPrice = 10_000 });

        new FinalQuoteBodyValidator(options).Validate(new FinalQuoteBody(price, _description)).IsValid.Should().Be(valid);
    }

    [Fact]
    public void FinalQuotePriceMessageShowsTheConfiguredBounds_R_13()
    {
        var options = Options.Create(new FinalQuoteOptions { MinPrice = 500, MaxPrice = 10_000 });

        var reasons = new FinalQuoteBodyValidator(options).Validate(new FinalQuoteBody(499, _description)).Errors
            .Where(x => x.PropertyName == "Precio").Select(x => x.ErrorMessage).ToArray();

        reasons.Should().ContainMatch("*between 500 and 10000*");
    }

    [Theory]
    [InlineData(499, false)]
    [InlineData(500, true)]
    [InlineData(10_000, true)]
    [InlineData(10_001, false)]
    public void AdjustmentAmountBoundsComeFromConfiguration_R_08(int amount, bool valid)
    {
        var options = Options.Create(new FinalQuoteOptions { MinPrice = 500, MaxPrice = 10_000 });

        new AdjustmentBodyValidator(options).Validate(new AdjustmentBody(amount, _reason)).IsValid.Should().Be(valid);
    }

    [Fact]
    public void AdjustmentAmountMessageShowsTheConfiguredBounds_R_08()
    {
        var options = Options.Create(new FinalQuoteOptions { MinPrice = 500, MaxPrice = 10_000 });

        var reasons = new AdjustmentBodyValidator(options).Validate(new AdjustmentBody(499, _reason)).Errors
            .Where(x => x.PropertyName == "MontoNuevo").Select(x => x.ErrorMessage).ToArray();

        reasons.Should().ContainMatch("*between 500 and 10000*");
    }

    [Theory]
    [InlineData(1000, 1100)]
    [InlineData(0, 100)]
    public void MinimumAdjustedAmount_UsesTheConfiguredRaise_R_08(int cap, long expected)
    {
        var options = new FinalQuoteOptions();

        FinalQuoteRules.MinimumAdjustedAmount(cap, options).Should().Be(expected);
    }

    [Fact]
    public void MinimumAdjustedAmount_UsesACustomRaise_AndNeverOverflows_R_08()
    {
        var options = new FinalQuoteOptions { MinRaise = 250 };

        FinalQuoteRules.MinimumAdjustedAmount(1000, options).Should().Be(1250);
        FinalQuoteRules.MinimumAdjustedAmount(int.MaxValue, options).Should().Be((long)int.MaxValue + 250);
    }

    [Fact]
    public void MinimumAdjustedAmount_RejectsMissingOptions_R_08()
    {
        var act = () => FinalQuoteRules.MinimumAdjustedAmount(1000, null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AdjustmentTooLowReason_ShowsTheConfiguredRaise_R_08()
    {
        FinalQuoteRules.AdjustmentTooLowReason(new FinalQuoteOptions()).Should().Contain("at least 100 pesos");
        FinalQuoteRules.AdjustmentTooLowReason(new FinalQuoteOptions { MinRaise = 250 }).Should().Contain("at least 250 pesos");
    }

    [Theory]
    [InlineData("MinPrice", "0")]
    [InlineData("MinPrice", "-1")]
    [InlineData("MaxPrice", "0")]
    [InlineData("MaxPrice", "-5")]
    [InlineData("MinRaise", "0")]
    [InlineData("MinRaise", "-100")]
    public async Task InvalidFinalQuoteLimits_PreventHostStartup_R_13(string key, string value)
    {
        using var host = CreateHost(new Dictionary<string, string?> { [$"Requests:FinalQuote:{key}"] = value });

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public async Task InvertedFinalQuoteBounds_PreventHostStartup_R_13()
    {
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["Requests:FinalQuote:MinPrice"] = "3000000",
            ["Requests:FinalQuote:MaxPrice"] = "1",
        });

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public async Task CustomFinalQuoteLimits_StartAndBind_R_13()
    {
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["Requests:FinalQuote:MinPrice"] = "10",
            ["Requests:FinalQuote:MaxPrice"] = "3000000",
            ["Requests:FinalQuote:MinRaise"] = "150",
        });
        await host.StartAsync();
        var options = host.Services.GetRequiredService<IOptions<FinalQuoteOptions>>().Value;

        (options.MinPrice, options.MaxPrice, options.MinRaise).Should().Be((10, 3_000_000, 150));
        await host.StopAsync();
    }

    private static IHost CreateHost(Dictionary<string, string?> values)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Configuration.AddInMemoryCollection(values);
        builder.Services.AddSingleton<IMongoClient>(_ => throw new InvalidOperationException("MongoDB should not be accessed."));
        builder.Services.AddRequestsModule();
        return builder.Build();
    }
}
