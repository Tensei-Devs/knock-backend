# Plan 067 — Sugerir el oficio con el análisis de imágenes de Azure

> Parte de `spec.md` (estado Borrador; no habilita código). Redactado el 2026-11-28.

## Enfoque
1. Resolver D-01 a D-04 y la autorización del recurso antes de escribir código; no se crea nada en Azure sin ella.
2. Reunir las fotos de ajuste y de evaluación y escribir la tabla etiqueta → oficio **antes** de ver los resultados de evaluación.
3. Puerto `IClasificadorDeFoto`, cliente con identidad administrada y servidor de Azure simulado, con pruebas primero.
4. Ruta con consentimiento, topes en Redis y respaldo por sinónimos; método nuevo de lectura en `IMediaApi`.
5. Terraform (`enable_azure_vision`, `F0` fijo) en un cambio aparte y con autorización.
6. Corrida real manual con autorización, reporte contra las líneas base, contrato, documentación y memoria.

## Archivos que se crearían o cambiarían
`src/Knock.Market.Api/Modules/Assistant/`, `src/Knock.Market.Api/Modules/Media/` (el método de lectura), `src/Knock.Gateway/appsettings.json`, el archivo de la tabla y la carpeta del conjunto de evaluación (por definir al implementar), `tests/`, `deploy/**` (aparte y con autorización), `docs/` y una entrada en `docs/memoria/`. `docs/openapi.v1.json` y los contratos por servicio son archivos protegidos.

## Estimación sin medir
Backend: 7 a 11 horas, más 2 a 4 de fotos y reporte. App (frontend 051): 3 a 5 horas.
