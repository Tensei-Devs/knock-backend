# Enmiendas de la auditoría de specs del backend, sin firmar (KNOCK-266)

## Qué cambió
Se agregan 17 notas de enmienda con su línea de firma sin marcar, una por spec: 002 (códigos de 429 y `not_a_technician`), 005, 009, 015, 016 y 018 (notas informales del 2026-11-12), 006 (R-05 con Redis caído), 020 (rutas de subida de fotos), 032 (ADR-007 aprobado), 034 (Front Door Standard frente al ADR-007), 037 (catálogo vigente de avisos), 042 (`tecnicoUsuarioId`), 049 (`id` mal formado responde 400), 056 (pruebas reales de la tabla de criterios), 057 (pruebas reales de los casos `TC-HU-068`), 062 (subida vencida responde 409) y 064 (ruta del gateway y tipo de aviso). Además, la nota del 2026-11-23 de la 059 recibe su línea de firma y deja de decir que no se marcan firmas.

## Por qué
En cada contradicción se verificó primero el código y el OpenAPI de `sprint-05` y se alineó la spec con lo que el código hace; ningún valor del código cambia. Todas están sin firma: valen solo cuando José marca su línea.

## A evitar
No fusionar este PR antes de la firma. No editar el texto de una nota después de firmada (el libro `docs/firmas/enmiendas.jsonl` guarda su SHA-256). Poner `rate_limited` en el gateway y en Identidad, unificar el 403 de Identidad con `service_not_allowed` o escribir las pruebas que faltan son tareas de código aparte.
