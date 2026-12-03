namespace Knock.Market.Api.Modules.Media.Domain;

/// <summary>Propósito de una imagen guardada en el flujo público (spec 032, R-04). Desde la enmienda del 2026-12-03 solo se emiten subidas públicas de perfil.</summary>
internal enum PropositoImagen { Perfil, Trabajo }

internal static class PropositoImagenExtensions
{
    /// <summary>Propósito privado (spec 062): las fotos de una solicitud no son una imagen pública y siguen el flujo de <c>MediaService</c>.</summary>
    public const string Solicitud = "solicitud";

    /// <summary>Foto de un trabajo terminado: privada desde la enmienda del 2026-12-03 (spec 050, R-28). <see cref="Parse"/> la sigue leyendo en las subidas públicas ya guardadas.</summary>
    public const string Trabajo = "trabajo";

    /// <summary>Propósitos que usan el almacenamiento privado.</summary>
    public static bool EsPrivado(string? value) => value is Solicitud or Trabajo;

    public static PropositoImagen? Parse(string? value) => value switch
    {
        "perfil" => PropositoImagen.Perfil,
        "trabajo" => PropositoImagen.Trabajo,
        _ => null,
    };

    public static string ToContractValue(this PropositoImagen proposito) => proposito switch
    {
        PropositoImagen.Perfil => "perfil",
        _ => "trabajo",
    };
}

/// <summary>Imagen pública ya interpretada: su propósito y la huella SHA-256 (64 hexadecimales en minúsculas) de los bytes recodificados.</summary>
internal sealed record ImagenPublica(PropositoImagen Proposito, string Huella, Uri Url);
