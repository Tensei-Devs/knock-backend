namespace Knock.UnitTest.Infrastructure;

/// <summary>Lectura de archivos del repositorio (documentación y configuración) para las pruebas estáticas de las specs de gobierno.</summary>
internal static class RepositoryFile
{
    /// <summary>Texto de un archivo del repositorio, buscado desde la carpeta de salida de la prueba hacia arriba hasta <c>Knock.slnx</c>.</summary>
    public static string Read(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Knock.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Knock.slnx was not found above the test output folder.");
        return File.ReadAllText(Path.Combine([root, .. parts]));
    }
}
