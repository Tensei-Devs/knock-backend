namespace Knock.Hosting.Http;

/// <summary>
/// Marca una credencial opaca (token de Firebase o de renovación, encabezados de la sesión del panel) que la revisión común de entradas no inspecciona (KNOCK-266):
/// su rechazo lo decide quien la verifica, con la respuesta uniforme que fija la spec (015, 016, 033). Un 422 propio distinguiría causas (anti-enumeración).
/// Nunca se usa en un texto que se guarde o se devuelva.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class OpaqueCredentialAttribute : Attribute;
