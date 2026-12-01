using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace Knock.Hosting.Http;

/// <summary>Topes de entrada de Kestrel comunes a todos los servicios y al gateway (KNOCK-266): ninguna petición puede traer un cuerpo, una línea o unas cabeceras desmesurados.</summary>
public static class KestrelLimitsExtensions
{
    /// <summary>Cuerpo máximo por defecto: 64 KiB. Cada endpoint declara el suyo con <c>[RequestSizeLimit]</c> (todos son menores); este es el techo de lo que no lo declara.</summary>
    public const long DefaultMaxBodyBytes = 64 * 1024;

    /// <summary>Suma máxima de cabeceras: 16 KiB (el JWT de sesión y el de Firebase caben con holgura).</summary>
    public const int MaxHeadersTotalBytes = 16 * 1024;

    /// <summary>Línea de petición máxima (método, ruta y consulta): 4 KiB.</summary>
    public const int MaxRequestLineBytes = 4 * 1024;

    /// <summary>Quita el encabezado <c>Server</c> y aplica los topes de cuerpo, cabeceras y línea de petición.</summary>
    public static KestrelServerOptions ApplyKnockLimits(this KestrelServerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.AddServerHeader = false;
        options.Limits.MaxRequestBodySize = DefaultMaxBodyBytes;
        options.Limits.MaxRequestHeadersTotalSize = MaxHeadersTotalBytes;
        options.Limits.MaxRequestLineSize = MaxRequestLineBytes;
        return options;
    }
}
