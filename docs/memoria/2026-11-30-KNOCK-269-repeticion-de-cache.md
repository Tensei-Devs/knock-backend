# KNOCK-269 · Repetición de la medición de caché del catálogo

## Qué cambió

`docs/evidencia/knock-269-cache-p95.md` agrega la tabla de la corrida del 2026-11-30, su conclusión y la captura del informe renderizado. No cambia código, configuración ni el script de medición.

## Por qué

La spec 010 (T-07) pide repetir la medición con el script oficial y la evidencia del 14 de noviembre ya no era la vigente. El PR necesitaba cerrar con una lectura de los números, no solo con la tabla.

## A evitar

- Presentar los milisegundos locales como latencia de producción o de capacidad: son 100 peticiones secuenciales por combinación contra Market local, con tres oficios de ejemplo.
- Borrar `catalog:gen:oficios` al preparar la caché fría. El script borra solo `catalog:oficios` a propósito: la generación es un contador persistente que impide resucitar datos antiguos.
