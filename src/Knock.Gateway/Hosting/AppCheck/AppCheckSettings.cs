namespace Knock.Gateway.Hosting.AppCheck;

/// <summary>
/// Configuración de la observación (spec 065, R-01 y §7.1). Solo existe con <c>AppCheck:Modo=observe</c>; con <c>off</c> (por omisión) es <c>null</c>.
/// No hay modo que exija el token: cualquier otro valor impide arrancar. Los errores nombran la clave, nunca su valor.
/// </summary>
internal sealed record AppCheckSettings(string ProjectNumber, IReadOnlyList<string> AllowedApps)
{
    public static AppCheckSettings? Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection("AppCheck");
        var mode = section["Modo"];
        if (mode is null or "off")
        {
            return null;
        }

        if (mode != "observe")
        {
            throw new InvalidOperationException("AppCheck:Modo must be 'off' or 'observe'.");
        }

        var project = section["NumeroDeProyecto"];
        if (string.IsNullOrEmpty(project) || !project.All(char.IsAsciiDigit))
        {
            throw new InvalidOperationException("AppCheck:NumeroDeProyecto is required (digits only) when AppCheck:Modo is 'observe'.");
        }

        var apps = section.GetSection("AppsPermitidas").Get<string[]>() ?? [];
        if (apps.Length == 0 || apps.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException("AppCheck:AppsPermitidas needs at least one app id, none of them blank, when AppCheck:Modo is 'observe'.");
        }

        return new AppCheckSettings(project, apps);
    }
}
