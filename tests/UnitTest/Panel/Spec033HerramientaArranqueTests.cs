using AwesomeAssertions;
using Knock.Identity.Api.Hosting.Procesos.Outbox;
using Knock.Identity.Api.Modules.Panel.Cli;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Knock.UnitTest.Panel;

/// <summary>Spec 033, R-25: la herramienta de alta debe arrancar en Development, donde el contenedor valida todos los descriptores al construirse.</summary>
public class Spec033HerramientaArranqueTests
{
    [Fact]
    public void El_Contenedor_De_La_Herramienta_Valida_En_Development_Sin_Descriptores_Sin_Registrar()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        PanelCliHost.ConfigureServices(builder.Services);
        builder.Services.AddSingleton<IPanelCliConsole, SystemPanelCliConsole>();
        builder.Services.AddSingleton<PanelCli>();

        var build = () => builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }).Dispose();

        build.Should().NotThrow();
    }

    [Fact]
    public async Task Un_Fallo_De_Dependencias_Al_Construir_Imprime_El_Mensaje_Seguro_Y_Sale_Con_1()
    {
        var console = new FakePanelConsole();

        var exit = await PanelCliHost.RunAsync(["alta"], Environments.Development, console, services => services.RemoveAll<IOutboxStore>());

        exit.Should().Be(1);
        console.Errors.Should().Contain("no se pudo completar el comando");
        console.Errors.Should().NotContain("IOutboxStore").And.NotContain("AggregateException");
    }
}
