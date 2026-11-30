# KNOCK-266 · App Check en modo de observación (spec 065)

## Qué cambió

- La puerta de entrada gana `Hosting/AppCheck`: con `AppCheck:Modo=observe` clasifica el encabezado `X-Firebase-AppCheck` de las rutas de la app, cuenta `knock.appcheck.requests` y escribe como máximo un registro `appcheck_observacion` por resultado, ruta y minuto. Nunca rechaza ni cambia una respuesta. Por omisión `off`: no registra ningún componente.
- Las llaves públicas se descargan en segundo plano (tiempo límite de 5 s, renovación cada 6 h, reintento a los 5 min y una renovación por `kid` desconocido cada 5 min como máximo).
- El encabezado se quita antes de reenviar, en cualquier modo.
- `deploy/apps` gana `enable_app_check_observe` (`false`), `app_check_project_number` y `app_check_allowed_app_ids`, con su prueba `tests/appcheck.tftest.hcl`. No se ejecutó `apply`.
- Sin dependencias nuevas: `IHttpClientFactory` y las bibliotecas JWT que la puerta de entrada ya tenía.

## Por qué

- Medir cuántas peticiones llegan de la app legítima antes de plantear exigirlo (spec 065; ADR-004 ya nombra App Check como control).
- La comprobación va después del límite por IP para no gastar verificación de firmas en peticiones ya rechazadas y antes de autenticar, porque no sustituye a la sesión.

## A evitar

- Agregar un modo que exija el token o activar «Aplicar» en la consola de Firebase: requiere otra spec firmada.
- Esperar la descarga de llaves dentro de una petición, o registrar el token, sus reclamos o la ruta con valores.
- Agregar otro registro del componente (por ejemplo, de fallas de descarga): CA-11 solo admite `appcheck_observacion`.

## Decidido

- Quitar el encabezado también en `off` (R-09 no distingue modo); pendiente de que quien aprueba lo confirme frente a R-01.
- D-01 a D-03 de la spec siguen abiertas: tener el código con `off` no cuenta como observación activa.
