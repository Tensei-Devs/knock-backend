namespace Knock.Gateway.Hosting.AppCheck;

/// <summary>
/// Configuración de App Check (spec 065, R-01, R-14 y §7.1). Solo existe con <c>AppCheck:Modo=observe</c> o <c>enforce</c>; con <c>off</c> (por omisión) es <c>null</c>.
/// <c>enforce</c> está apagado en todos los ambientes hasta validar la compatibilidad; cualquier otro valor impide arrancar. Los errores nombran la clave, nunca su valor.
/// </summary>
internal sealed record AppCheckSettings(string ProjectNumber, IReadOnlyList<string> AllowedApps, bool Enforce)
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

        if (mode is not ("observe" or "enforce"))
        {
            throw new InvalidOperationException("AppCheck:Modo must be 'off', 'observe' or 'enforce'.");
        }

        var project = section["NumeroDeProyecto"];
        if (string.IsNullOrEmpty(project) || !project.All(char.IsAsciiDigit))
        {
            throw new InvalidOperationException("AppCheck:NumeroDeProyecto is required (digits only) unless AppCheck:Modo is 'off'.");
        }

        var apps = section.GetSection("AppsPermitidas").Get<string[]>() ?? [];
        if (apps.Length == 0 || apps.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException("AppCheck:AppsPermitidas needs at least one app id, none of them blank, unless AppCheck:Modo is 'off'.");
        }

        return new AppCheckSettings(project, apps, mode == "enforce");
    }
}
