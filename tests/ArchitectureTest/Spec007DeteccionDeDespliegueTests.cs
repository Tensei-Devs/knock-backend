using System.Diagnostics;
using AwesomeAssertions;
using Xunit;

namespace Knock.ArchitectureTest;

/// <summary>
/// Spec 007, DEP-01 (KNOCK-296): ejecuta el paso real de detección de <c>ci-deploy.yml</c> sobre un repositorio temporal, con un
/// <c>az</c> sustituto que devuelve la imagen viva de cada servicio. No se conecta a Azure ni a GitHub.
/// </summary>
public sealed class Spec007DeteccionDeDespliegueTests
{
    // Historia: base -> cambia Identidad (fusión que no se desplegó) -> cambia Mercado -> solo documentación (HEAD).
    private const string _history = """
        set -e
        git init -q .
        git config user.email prueba@example.invalid
        git config user.name prueba
        git config commit.gpgsign false
        git config core.hooksPath no-hooks
        save() { mkdir -p "$(dirname "$1")"; echo "$2" >> "$1"; git add -- "$1"; git commit -qm "$2"; git rev-parse HEAD; }
        BASE=$(save src/Knock.Gateway/a.cs base)
        IDENTITY=$(save src/Knock.Identity.Api/a.cs identidad)
        MARKET=$(save src/Knock.Market.Api/a.cs mercado)
        DOCS=$(save docs/a.md documentacion)
        az() {
          local name=""
          while [ $# -gt 0 ]; do [ "$1" = "--name" ] && name="${2#knock-}"; shift; done
          local variable="LIVE_${name}"
          local commit="${!variable}"
          [ -n "$commit" ] || return 1
          case "$commit" in BASE|IDENTITY|MARKET|DOCS) commit="${!commit}";; esac
          echo "registro.example.invalid/knock-${name}:${commit}"
        }
        GITHUB_OUTPUT=salida.txt
        RESOURCE_GROUP=grupo-de-prueba

        """;

    [Fact]
    public async Task AServiceChangedInAMergeThatWasNotDeployed_IsRebuiltByTheNextOne_CA_007_05()
    {
        var outputs = await DetectAsync(gateway: "BASE", identity: "BASE", messaging: "BASE", market: "IDENTITY");

        outputs.Should().BeEquivalentTo("gateway=false", "identity=true", "messaging=false", "market=true");
    }

    [Fact]
    public async Task AServiceWhoseLiveImageHasNoLaterChanges_IsNotRebuilt_CA_007_06()
    {
        var outputs = await DetectAsync(gateway: "BASE", identity: "IDENTITY", messaging: "BASE", market: "MARKET");

        outputs.Should().BeEquivalentTo("gateway=false", "identity=false", "messaging=false", "market=false");
    }

    [Fact]
    public async Task AnUnreadableOrUnknownLiveImage_RebuildsTheService_DEP_01()
    {
        var outputs = await DetectAsync(gateway: "", identity: "latest", messaging: new string('0', 40), market: "DOCS");

        outputs.Should().BeEquivalentTo("gateway=true", "identity=true", "messaging=true", "market=false");
    }

    private static async Task<string[]> DetectAsync(string gateway, string identity, string messaging, string market)
    {
        var folder = Directory.CreateTempSubdirectory("knock-deteccion-");
        try
        {
            // Ruta absoluta del intérprete: no se busca en PATH.
            var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? @"C:\Program Files\Git\bin\bash.exe" : "/bin/bash", ["--noprofile", "--norc", "-s"])
            {
                WorkingDirectory = folder.FullName,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.Environment["LIVE_gateway"] = gateway;
            start.Environment["LIVE_identity"] = identity;
            start.Environment["LIVE_messaging"] = messaging;
            start.Environment["LIVE_market"] = market;

            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.StandardInput.WriteAsync((_history + DetectionScript()).ReplaceLineEndings("\n"));
            process.StandardInput.Close();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));

            process.ExitCode.Should().Be(0, "{0}{1}", await output, await error);
            return await File.ReadAllLinesAsync(Path.Combine(folder.FullName, "salida.txt"));
        }
        finally
        {
            Delete(folder);
        }
    }

    /// <summary>El bloque <c>run</c> del paso <c>id: d</c> del trabajo <c>detect</c>, tal como está en el flujo.</summary>
    private static string DetectionScript()
    {
        var lines = File.ReadAllLines(Path.Combine(AutorizacionDeclaradaTests.RepositoryRoot(), ".github", "workflows", "ci-deploy.yml"));
        var step = Array.FindIndex(lines, line => line.Trim() == "- id: d");
        step.Should().BeGreaterThan(0, "el paso de detección de ci-deploy sigue identificado como «d»");
        lines[step + 1].Trim().Should().Be("run: |");
        var body = lines.Skip(step + 2).TakeWhile(line => line.Length == 0 || line.StartsWith("          ", StringComparison.Ordinal));

        return string.Join('\n', body.Select(line => line.Trim())) + "\n";
    }

    private static void Delete(DirectoryInfo folder)
    {
        // Git deja sus objetos como solo lectura; en Windows eso impide borrar la carpeta.
        foreach (var file in folder.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        folder.Delete(recursive: true);
    }
}
