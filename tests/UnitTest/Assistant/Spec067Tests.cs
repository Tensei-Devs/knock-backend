using AwesomeAssertions;
using Knock.Market.Api.Modules.Assistant;
using Knock.Market.Api.Modules.Assistant.Data;
using Knock.Market.Api.Modules.Assistant.Services.Vision;
using Knock.Market.Api.Modules.Media.Data;
using Knock.Market.Api.Modules.Media.Domain;
using Knock.Market.Api.Modules.Media.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace Knock.UnitTest.Assistant;

/// <summary>Spec 067: dueño de la foto, registro del módulo, opciones, claves de los topes y forma de la infraestructura.</summary>
public sealed class Spec067Tests
{
    private static readonly string[] _folders = ["infra", "apps"];

    [Fact]
    public async Task Solo_La_Foto_Propia_Lista_Y_De_Solicitud_Entrega_Sus_Bytes_CA_067_04()
    {
        var files = new InMemoryMediaFileStore();
        var blobs = new InMemoryMediaBlobStore();
        var media = new MediaService(files, blobs, null!, null!, TimeProvider.System);
        var ready = MediaFile.CreatePending("ana", MediaUsage.Request, "image/jpeg", 10, DateTimeOffset.UtcNow);
        var job = MediaFile.CreatePending("ana", MediaUsage.Job, "image/jpeg", 10, DateTimeOffset.UtcNow);
        var pending = MediaFile.CreatePending("ana", MediaUsage.Request, "image/jpeg", 10, DateTimeOffset.UtcNow);
        foreach (var file in new[] { ready.MarkReady(10, 10, DateTimeOffset.UtcNow), job.MarkReady(10, 10, DateTimeOffset.UtcNow), pending })
        {
            await files.AddPendingWithinLimitAsync(file, 10, DateTimeOffset.UtcNow, CancellationToken.None);
            if (file.ReducedBlob is { } reduced)
            {
                blobs.UploadRaw(reduced, [1, 2, 3]);
            }
        }

        (await media.ReadReducedAsync(ready.Id, "ana", MediaUsage.Request, CancellationToken.None)).Should().Equal(1, 2, 3);
        (await media.ReadReducedAsync(ready.Id, "otra", MediaUsage.Request, CancellationToken.None)).Should().BeNull();
        (await media.ReadReducedAsync(job.Id, "ana", MediaUsage.Request, CancellationToken.None)).Should().BeNull();
        (await media.ReadReducedAsync(pending.Id, "ana", MediaUsage.Request, CancellationToken.None)).Should().BeNull();
        (await media.ReadReducedAsync(Guid.NewGuid(), "ana", MediaUsage.Request, CancellationToken.None)).Should().BeNull();
    }

    private static ServiceProvider Module(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddAssistantModule(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Apagado_Por_Omision_No_Registra_Cliente_De_Azure_CA_067_05()
    {
        await using var provider = Module([]);

        provider.GetRequiredService<IOptions<SugerenciaOficioOptions>>().Value.Habilitado.Should().BeFalse();
        provider.GetRequiredService<IClasificadorDeFoto>().Should().NotBeOfType<AzureVisionClasificador>();
    }

    [Fact]
    public async Task Encendido_Usa_El_Cliente_De_Azure_Sin_Llave_CA_067_02()
    {
        await using var provider = Module(new()
        {
            ["SugerenciaOficio:Habilitado"] = "true",
            ["SugerenciaOficio:Vision:Endpoint"] = "https://vision.example.invalid/",
            ["ConnectionStrings:KnockRedis"] = "127.0.0.1:1,abortConnect=false",
        });

        provider.GetRequiredService<IClasificadorDeFoto>().Should().BeOfType<AzureVisionClasificador>();
        typeof(VisionSection).GetProperties().Should().HaveCount(2, "solo el endpoint y la versión: no existe ninguna llave");
    }

    [Theory]
    [InlineData("http://vision.example.invalid/", 4000, 15, 0.5)]
    [InlineData(null, 4000, 15, 0.5)]
    [InlineData("https://vision.example.invalid/", 5001, 15, 0.5)]
    [InlineData("https://vision.example.invalid/", 4000, 21, 0.5)]
    [InlineData("https://vision.example.invalid/", 4000, 15, 0)]
    public void Opciones_Fuera_Del_Nivel_Gratuito_O_Sin_Https_No_Arrancan_CA_067_08(string? endpoint, int month, int minute, double threshold)
    {
        var options = new SugerenciaOficioOptions
        {
            Habilitado = true,
            Vision = new() { Endpoint = endpoint },
            Umbral = threshold,
            Limites = new() { LlamadasPorMes = month, LlamadasPorMinuto = minute },
        };

        new SugerenciaOficioOptionsValidator().Validate(null, options).Failed.Should().BeTrue();
    }

    [Fact]
    public void Valores_Por_Omision_Son_Los_De_La_Spec_CA_067_08()
    {
        var options = new SugerenciaOficioOptions();

        options.Habilitado.Should().BeFalse();
        options.TiempoMaximoSegundos.Should().Be(5);
        options.Limites.LlamadasPorMes.Should().Be(4000);
        options.Limites.LlamadasPorMinuto.Should().Be(15);
        options.Limites.LlamadasPorPersonaPorDia.Should().Be(5);
        new SugerenciaOficioOptionsValidator().Validate(null, options).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Las_Claves_De_Los_Topes_No_Llevan_La_Persona_CA_067_10()
    {
        var keys = ConsumoSugerenciaRedis.Claves("persona-ficticia", new DateTimeOffset(2026, 11, 29, 23, 59, 30, TimeSpan.Zero)).Select(k => k.ToString()).ToArray();

        keys[0].Should().Be("sugerencia:mes:202611");
        keys[1].Should().Be("sugerencia:minuto:202611292359");
        keys[2].Should().StartWith("sugerencia:persona:").And.EndWith(":20261129").And.NotContain("persona-ficticia");
    }

    /// <summary>Control estático; el plan de verdad lo prueban <c>deploy/infra/tests/vision.tftest.hcl</c> y <c>deploy/apps/tests/replicas.tftest.hcl</c>.</summary>
    [Fact]
    public void Terraform_Fija_F0_Sin_Llaves_Y_Apagado_CA_067_12()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Knock.slnx")))
        {
            directory = directory.Parent;
        }

        var deploy = Path.Combine(directory!.FullName, "deploy");
        var infra = File.ReadAllText(Path.Combine(deploy, "infra", "main.tf")).ReplaceLineEndings("\n");
        var start = infra.IndexOf("resource \"azurerm_cognitive_account\" \"vision\"", StringComparison.Ordinal);
        start.Should().BePositive();
        var block = infra[start..infra.IndexOf("\n}\n", start, StringComparison.Ordinal)];
        block.Should().MatchRegex(@"count\s+= var\.enable_azure_vision \? 1 : 0").And.MatchRegex(@"kind\s+= ""ComputerVision""")
            .And.MatchRegex(@"sku_name\s+= ""F0""").And.MatchRegex(@"local_auth_enabled\s+= false");
        foreach (var variables in _folders.Select(folder => File.ReadAllText(Path.Combine(deploy, folder, "variables.tf"))))
        {
            variables.Should().Contain("variable \"enable_azure_vision\"").And.NotContain("azure_vision_sku");
        }
    }
}
