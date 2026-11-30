# 2026-11-29 · KNOCK-171 · Moderación del chat en Mensajería

## Qué cambió
Mensajería registra el moderador de la spec 031 (`AddModerationModule`) cuando `Moderacion:Habilitado` está encendido o `Moderacion:Modo` es `solo_local`. Terraform le da el punto de conexión y el rol `Cognitive Services User` con `enable_content_safety`. No se aplicó nada ni se tocó Azure.

## Por qué
El código de moderación de Mercado se compila también dentro de Mensajería como archivos enlazados, con espacio de nombres propio. Así hay un solo cliente y una sola lista, sin excepción de duplicación (archivo protegido) ni biblioteca nueva (pediría cambiar la constitución). Cambia el texto de la spec 031: la enmienda queda sin firmar.

**Hallazgo:** En el entorno de dev (`Development`) rige `Moderacion:PermitirSinModeracion=true` de `appsettings.Development.json`, así que los mensajes del chat se guardan sin revisión mientras Content Safety esté apagado.

## A evitar
Un archivo nuevo en `Modules/Moderation/Services/` de Mercado se compila en los dos servicios: sus `using` y su `namespace` necesitan la condición `KNOCK_MESSAGING`, y no debe depender de nada propio de Mercado.
