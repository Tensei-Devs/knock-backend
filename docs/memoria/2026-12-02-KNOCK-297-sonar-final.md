# KNOCK-297 · Hallazgos abiertos de SonarCloud y detección de despliegue (spec 007)

## Qué cambió

- `db/scripts/convert_geonames_mx.py`: las rutas del zip y de la salida pasan por `ruta_segura` y deben quedar dentro del repositorio o de la carpeta temporal (`pythonsecurity:S8707`). Prueba en `tests/db-py/test_convert_geonames_mx.py`.
- Pruebas: los caracteres bidireccionales y el BOM van escapados (`text:S6389`), los casos de `AnOpaqueCredential_IsLeftToItsVerifier` se enumeran por nombre (`xUnit1045`) y cuatro expresiones usan su `[GeneratedRegex]` (`SYSLIB1045`).
- `Spec007DeteccionDeDespliegueTests` ejecuta el bloque real del paso de detección de `ci-deploy.yml` sobre un repositorio temporal con un `az` sustituto (CA-007-05, CA-007-06 y DEP-01).
- `Spec058RetiroTests` y la prueba nueva reutilizan `AutorizacionDeclaradaTests.RepositoryRoot()`.

## Por qué

- La calificación de seguridad C venía de cinco vulnerabilidades: tres caracteres bidireccionales en pruebas y dos rutas sin validar en el conversor.
- CA-007-05 y CA-007-06 no tenían prueba nominal y su regla vive en el flujo: ejecutar el mismo bloque detecta un cambio que la rompa.

## A evitar

- Escribir caracteres de control o bidireccionales literales en una prueba: usa la secuencia de escape.
- Copiar el paso de detección dentro de la prueba: se lee del flujo; si cambia el identificador `d` del paso, la prueba falla a propósito.
- Los tres `python:S8786` de `scripts/` siguen abiertos: `scripts/**` está protegido y el parche espera autorización.
