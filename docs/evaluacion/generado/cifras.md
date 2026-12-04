# Cifras de evidencia del backend

Generado el 2026-12-04 sobre el commit `a099366e` (rama `fix/KNOCK-288-moderate-identity-text`). **No edites este archivo a mano:** corre `python docs/evaluacion/generar_evidencia.py`.

## Endpoints
_estático: operaciones de los openapi*.json (ruta × método)_

| Contrato | Operaciones |
|---|---|
| `openapi.identity.v1.json` | 64 |
| `openapi.messaging.v1.json` | 25 |
| `openapi.publico.v1.json` | 153 |
| `openapi.v1.json` | 92 |
| **Total** | **334** |

## Pruebas (recuento estático)
_estático: atributos [Fact] y [Theory] en tests/<Tipo> (NO es una corrida; una Theory cuenta una vez)_

| Tipo | `[Fact]` | `[Theory]` |
|---|---|---|
| UnitTest | 1369 | 465 |
| IntegrationTest | 1022 | 113 |
| SecurityTest | 230 | 82 |
| DatabaseTest | 172 | 30 |
| ArchitectureTest | 40 | 12 |
| ContractTest | 19 | 13 |
| PerformanceTest | 0 | 0 |

Las cifras de una corrida real (casos ejecutados, cobertura) salen del artefacto `api-reports` y del log del job «API — build, formato y pruebas» de `ci-pr`; no se mezclan con este recuento.

## Agentes y skills
_estático: archivos por carpeta. La canónica es .agents/ (las demás son reflejos); hay que fijar y documentar cuál cuenta_

| Carpeta | Cantidad |
|---|---|
| agentes · `.agents/agents` | 7 |
| agentes · `.claude/agents` | 7 |
| agentes · `.github/agents` | 7 |
| agentes · `.opencode/agents` | 11 |
| skills · `.agents/skills` | 17 |
| skills · `.claude/skills` | 17 |
| skills · `.opencode/skills` | 25 |

## Memoria
_estático: Memoria.md (historial hasta 2026-11-20) y docs/memoria/ (un archivo por PR desde 2026-11-21)_

- `Memoria.md`: 1430 líneas y 257 secciones.
- `docs/memoria/`: 232 entradas por tarea.

## Specs
_estático: filas de tabla de specs/*/task.md por la palabra con que empieza el estado (task.md puede estar desactualizado)_

- Specs: 73.
- Tareas por estado: hecha 453, otro 42, parcial 90, pendiente 43

## Réplicas por entorno
_estático: bloque replicas de deploy/apps/envs/*.tfvars (NO es el estado desplegado; para eso, az containerapp replica list)_

- `dev`: gateway 1-1, identity 1-1, messaging 1-1, market 1-1
- `evaluacion`: gateway 2-2, identity 2-2, messaging 2-2, market 2-2
