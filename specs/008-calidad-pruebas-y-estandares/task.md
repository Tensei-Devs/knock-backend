# Tareas 008 — Calidad, pruebas y estándares

> **Estado:** T-01 a T-06 hechas (conciliado el 2026-11-23 y verificado el 2026-11-29, con evidencia por fila). `python scripts/sdd_lint.py --trace 008` sigue marcando CA-01 a CA-04 sin prueba con ID: se verifican con el analizador, el job de cobertura, la revisión del PR y el propio trazador, y falta marcarlos «(comando)» en la spec (que no se edita aquí).

| Tarea | Qué se hace | Cubre | Estado |
|---|---|---|---|
| T-01 | Crear `.editorconfig` y reglas de analizadores | R-01, R-02 · CA-01 | hecha: `.editorconfig` en la raíz |
| T-02 | Configurar warnings como errores | R-01 | hecha: `TreatWarningsAsErrors` en `Directory.Build.props` |
| T-03 | Definir el esquema de nombres de pruebas con el ID del criterio | R-04 | hecha (verificado 2026-11-29, KNOCK-266): el esquema de nombres está definido en `scripts/sdd_lint.py` (`--help` y `--trace`): `TC_<ID>_<KK>` para HU, TT y BUG y `CA_<NNN>_<KK>` para las specs numeradas, con el número de la spec obligatorio; lo usan las pruebas (por ejemplo `Spec060ReglasTests`, `CA_060_04`) y el trazador lo exige en `_governance.yml` |
| T-04 | Configurar la cobertura y su umbral | R-05 · CA-02 | hecha (verificado 2026-11-29, KNOCK-266): `ci-pr.yml` fija `MIN_LINES: "60"` y `MIN_BRANCHES: "50"` y el job `coverage` corre `scripts/check_coverage.py` con esos valores; el job `gate` exige que `coverage` termine en `success` cuando el cambio trae código. Que un PR por debajo del mínimo falle (CA-02) lo ejecuta el CI; no se corrió aquí |
| T-05 | Documentar la definición de terminado y el registro de dependencias | R-03, R-06, R-07 · CA-03 | hecha (verificado 2026-11-29, KNOCK-266): la definición de terminado está en `CONTRIBUTING.md` §4 y el registro de dependencias en §6 (necesidad, licencia, mantenimiento y vulnerabilidades en el PR y en `Memoria.md` o `docs/memoria/`). CA-03 es una revisión de PR y no tiene chequeo automático |
| T-06 | Agregar el script de trazabilidad criterio ↔ prueba y correrlo en el CI | R-08 · CA-04 | hecha: `scripts/sdd_lint.py --trace` corre en `.github/workflows/_governance.yml` |

## Definición de terminado
- Los criterios de aceptación de `spec.md` están cubiertos por pruebas en verde.
- El CI está en verde, un par revisó el cambio y `Memoria.md` está al día.
