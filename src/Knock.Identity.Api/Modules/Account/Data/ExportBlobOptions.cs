using Microsoft.Extensions.Options;

namespace Knock.Identity.Api.Modules.Account.Data;

/// <summary>
/// Cuenta de almacenamiento privada de las exportaciones (sección <c>Exportaciones:Blob</c>, spec 039, R-22; la cuenta de la spec 025). <c>Habilitado</c> es el interruptor y viene apagado: sin él queda
/// <c>UnavailableExportStorage</c>, que falla cerrado. Nada de esto es secreto: el acceso es con la identidad administrada, sin llaves de cuenta.
/// </summary>
internal sealed class ExportBlobOptions
{
    public const string SectionName = "Exportaciones:Blob";

    public bool Habilitado { get; set; }

    /// <summary>Dirección <c>https</c> de la cuenta privada.</summary>
    public string CuentaUrl { get; set; } = string.Empty;
}

internal sealed class ExportBlobOptionsValidator : IValidateOptions<ExportBlobOptions>
{
    public ValidateOptionsResult Validate(string? name, ExportBlobOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return !options.Habilitado || (Uri.TryCreate(options.CuentaUrl, UriKind.Absolute, out var account) && account.Scheme == Uri.UriSchemeHttps)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("Exportaciones:Blob:CuentaUrl must be an absolute https address when the switch is on.");
    }
}
