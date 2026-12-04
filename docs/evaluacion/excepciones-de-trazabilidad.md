# Excepciones de trazabilidad

Desviaciones conocidas de las reglas de ramas y commits que se conservan sin reescribir el historial publicado.

## 2026-12-04 · Ámbitos de commit del PR #542 (KNOCK-288)

La regla de mensajes (`scripts/ci/branch_rules.py`) no admite los ámbitos `market` ni `specs`; los equivalentes eran `requests` y `docs`.

| Commit | Mensaje |
|---|---|
| `95a39b66` | `feat(market): publish and withdraw work photos with the client's permission (KNOCK-288)` |
| `db8dd023` | `refactor(market): keep the work photo store header distinct for the duplication check (KNOCK-288)` |
| `9af3e38e` | `docs(specs): add the signature lines for the work photo amendments (KNOCK-288)` |
| `2376e759` | `docs(specs): name the owner of the work photo decision (KNOCK-288)` |

- **Por qué no lo detuvo el CI:** el trabajo «Rama, commits y PR (branch-name)» solo corre cuando la variable del repositorio `ENFORCE_BRANCH_RULES` vale `true`; en estos PR se omitió.
- **Decisión:** no se reescribe el historial (ya está en `main` y la rama del reporte de visita bloqueada parte de él).
- **Alcance:** solo el nombre del ámbito. La clave de Jira, las firmas de las enmiendas, las pruebas y la compuerta de CI del PR no cambian.
- **Comprobación:** `git log --format='%h %s' 55f76665^1..55f76665^2`.
