using AwesomeAssertions;
using Xunit;

namespace Knock.ArchitectureTest;

/// <summary>KNOCK-266: los tres servicios registran el filtro común de entradas antes del de validación, y cada arranque aplica los topes de Kestrel.</summary>
public sealed class InputGuardWiringTests
{
    public static TheoryData<string, string> Registrations => new()
    {
        { "src/Knock.Identity.Api/Hosting/KnockApplicationExtensions.cs", "AddKnockInputGuard(" },
        { "src/Knock.Market.Api/Hosting/KnockApplicationExtensions.cs", "AddKnockInputGuard(" },
        { "src/Knock.Messaging.Api/Program.cs", "AddKnockInputGuard(" },
    };

    [Theory]
    [MemberData(nameof(Registrations))]
    public void Service_Registers_The_Input_Guard_Before_The_Validation_Filter(string file, string call)
    {
        var text = File.ReadAllText(Path.Combine(RepositoryRoot(), file));

        text.Should().Contain(call);
        text.IndexOf(call, StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("Filters.Add<ValidationFilter>()", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("src/Knock.Hosting/Security/SecurityExtensions.cs")]
    [InlineData("src/Knock.Gateway/Program.cs")]
    [InlineData("src/Knock.Messaging.Api/Program.cs")]
    public void Every_Kestrel_Host_Applies_The_Shared_Limits(string file) =>
        File.ReadAllText(Path.Combine(RepositoryRoot(), file)).Should().Contain("ApplyKnockLimits()");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Knock.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Knock.slnx was not found above the test output directory.");
    }
}
