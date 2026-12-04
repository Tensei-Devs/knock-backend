using System.Security.Claims;
using AwesomeAssertions;
using Knock.Contracts.Moderation;
using Knock.Identity.Api.Hosting;
using Knock.Identity.Api.Modules.TextModeration.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>Spec 031 en Identidad: los reportes usan el mismo moderador que Mercado y sin moderación configurada no se registra nada (rige el respaldo, que falla cerrado). Sin red.</summary>
public sealed class Spec031ModeradorIdentidadTests
{
    private static ServiceProvider Build(string? mode, string? sub)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Moderacion:Modo"] = mode }).Build();
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        if (sub is not null)
        {
            accessor.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", sub)], "test"));
        }

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IHttpContextAccessor>(accessor);
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = Environments.Development });
        services.AddLogging();
        services.AddIdentityTextModeration(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task WithoutModerationConfigured_OnlyTheLocalListIsRegistered_CA_031_13()
    {
        await using var provider = Build(null, "persona");

        provider.GetService<IContentModerator>().Should().BeNull();
        provider.GetService<ListaLocal>().Should().NotBeNull();
    }

    [Theory]
    [InlineData("la fuga del lavabo sigue", ModerationOutcome.Allowed)]
    [InlineData("eres un pendejo", ModerationOutcome.Rejected)]
    public async Task LocalOnlyMode_ReviewsTheReportText_CA_031_01(string text, ModerationOutcome expected)
    {
        await using var provider = Build("solo_local", "persona");

        var result = await provider.GetRequiredService<IContentModerator>().ReviewTextAsync(text, CancellationToken.None);

        result.Outcome.Should().Be(expected);
    }

    [Fact]
    public async Task WithoutASessionOrForImages_ItFailsClosed_CA_031_05()
    {
        await using var provider = Build("solo_local", null);
        var moderator = provider.GetRequiredService<IContentModerator>();

        (await moderator.ReviewTextAsync("texto limpio", CancellationToken.None)).Outcome.Should().Be(ModerationOutcome.Unavailable);
        (await moderator.ReviewImageAsync(new byte[] { 1 }, CancellationToken.None)).Outcome.Should().Be(ModerationOutcome.Unavailable);
    }
}
