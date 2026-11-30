# KNOCK-266 · Límites de monto configurables (specs 020 y 049)

## Qué cambió

- Los límites de monto salen de configuración con los mismos valores por omisión: `Requests:Pricing` (`MinAmount` 1, `MaxAmount` 200000) y `Requests:FinalQuote` (`MinPrice` 1, `MaxPrice` 2000000, `MinRaise` 100). Se validan al arrancar, los usan validadores y dominio y los motivos de error muestran los valores configurados.
- Las specs 020 y 049 reciben la nota de enmienda del 2026-11-29 con su línea de firma sin marcar. Sin cambio de rutas ni del contrato OpenAPI.

## Por qué

- Cambiar un límite exigía recompilar porque eran constantes del código.

## A evitar

- Volver a escribir un límite como constante en un validador o en el dominio.
- Asumir que el motivo siempre llega al cliente: el filtro de validación lo cambia por el genérico cuando contiene como subcadena el valor enviado (por ejemplo, un 0).
