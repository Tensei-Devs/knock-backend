# Cifras de evidencia del backend

Generado el 2026-12-04 sobre el commit `db5d17d4` (rama `docs/KNOCK-288-closing-evidence`). **No edites este archivo a mano:** corre `python docs/evaluacion/generar_evidencia.py`.

## Endpoints
_estático: operaciones de los openapi*.json (ruta × método)_

| Contrato | Operaciones |
|---|---|
| `openapi.identity.v1.json` | 65 |
| `openapi.messaging.v1.json` | 25 |
| `openapi.publico.v1.json` | 153 |
| `openapi.v1.json` | 92 |
| **Total** | **335** |

## Pruebas (recuento estático)
_estático: atributos [Fact] y [Theory] en tests/<Tipo> (NO es una corrida; una Theory cuenta una vez)_

| Tipo | `[Fact]` | `[Theory]` |
|---|---|---|
| UnitTest | 1372 | 467 |
| IntegrationTest | 1028 | 113 |
| SecurityTest | 232 | 84 |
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

- `Memoria.md`: 1448 líneas y 261 secciones.
- `docs/memoria/`: 232 entradas por tarea.

## Specs
_estático: filas de tabla de specs/*/task.md por la palabra con que empieza el estado (task.md puede estar desactualizado)_

- Specs: 73.
- Tareas por estado: hecha 453, otro 43, parcial 90, pendiente 43

## Réplicas por entorno
_estático: bloque replicas de deploy/apps/envs/*.tfvars (NO es el estado desplegado; para eso, az containerapp replica list)_

- `dev`: gateway 1-1, identity 1-1, messaging 1-1, market 1-1
- `evaluacion`: gateway 2-2, identity 2-2, messaging 2-2, market 2-2

## GitHub
_consulta: gh api (solo lectura)_

```
{
  "repositorio": "Tensei-Devs/knock-backend",
  "rama_predeterminada": "main",
  "rulesets": "2",
  "seguridad": "{\"dependabot_security_updates\":\"enabled\",\"secret_scanning\":\"enabled\",\"secret_scanning_non_provider_patterns\":\"disabled\",\"secret_scanning_push_protection\":\"enabled\",\"secret_scanning_validity_checks\":\"disabled\"}",
  "ci_deploy_ultimas": "[{\"conclusion\":\"success\",\"createdAt\":\"2026-12-04T09:12:09Z\"},{\"conclusion\":\"success\",\"createdAt\":\"2026-12-04T08:19:49Z\"},{\"conclusion\":\"skipped\",\"createdAt\":\"2026-12-04T07:34:44Z\"},{\"conclusion\":\"success\",\"createdAt\":\"2026-12-03T16:39:52Z\"},{\"conclusion\":\"success\",\"createdAt\":\"2026-12-03T09:45:59Z\"}]"
}
```

## SonarCloud
_consulta: https://sonarcloud.io/api/qualitygates/project_status (rama principal)_

- Proyecto: `Tensei-Devs_knock-backend`
- **Quality gate: OK**
- Captura manual (si la API no responde): _vacío_
