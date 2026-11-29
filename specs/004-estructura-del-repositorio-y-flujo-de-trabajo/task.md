# Tareas 004 — Estructura del repositorio y flujo de trabajo

> **Estado (resumen de la tabla, 2026-11-29):** 6 hechas (T-01, T-02, T-03, T-04, T-05, T-06). El detalle y la evidencia de cada una están en su fila.

| Tarea | Qué se hace | Cubre | Estado |
|---|---|---|---|
| T-01 | Crear `README.md`, `CONTRIBUTING.md` y `SECURITY.md` | R-01, R-02 | hecha (README, CONTRIBUTING y SECURITY existen desde la migración) |
| T-02 | Crear las plantillas de PR (con «Uso de IA») y de issue | R-04, R-07 · CA-03, CA-04 | hecha (plantilla con «Uso de IA» y motivo de la aprobación del líder) |
| T-03 | Definir CODEOWNERS | R-04 · CA-02, CA-06 | hecha (`.github/CODEOWNERS`; no se hace cumplir en repos privados gratuitos) |
| T-04 | Escribir el validador de commits y de ramas | R-02, R-03 · CA-01 | hecha (`branch_rules.py` con pruebas en `scripts/ci/test_branch_rules.py`) |
| T-05 | Documentar la protección de ramas recomendada | R-01, R-04 · CA-02 | hecha (`.github/rulesets/README.md` y `docs/BRANCH_PROTECTION.md`) |
| T-06 | Registrar en `Memoria.md` la regla de spec aprobada antes del código | R-05, R-06 | hecha (`Memoria.md`) |

## Definición de terminado
- Los criterios de aceptación de `spec.md` están cubiertos por pruebas en verde.
- El CI está en verde, un par revisó el cambio y `Memoria.md` está al día.
