# Plan 066 — Bloquear desde una conversación

> Parte de `spec.md` (estado Borrador; no habilita código). Redactado el 2026-11-28.

## Enfoque
1. Firmar la enmienda a la spec 043 (BLO-03, `origen`, `etiqueta`, `bloqueoId`) junto con esta spec.
2. Mensajería: ruta interna de contraparte y etiqueta con su permiso, pruebas primero.
3. Identidad: cliente interno, `POST`, lista de bloqueos de chat y `DELETE` por `bloqueoId`, reutilizando las reglas de bloqueo de la spec 043.
4. Contrato (con oasdiff), matriz de límites y memoria.

## Archivos que se crearían o cambiarían
`src/Knock.Identity.Api/Modules/Safety/`, `src/Knock.Messaging.Api/Modules/Conversaciones/`, `tests/`, `docs/endpoints.md`, `docs/rate-limit-matrix.md` y una entrada en `docs/memoria/`. `docs/openapi.v1.json` y los contratos por servicio son archivos protegidos: su cambio necesita autorización.

## Estimación sin medir
7 a 11 horas en el backend con las pruebas, sin contar el CI ni la revisión. En la app (enmienda o spec propia y pantalla), 2 a 4 horas más.
