# Spec 019 — MCP del proyecto (backend)

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`
> **Requisito del profesor:** RP-72 (establecer MCP al final, en backend y en móvil) y RP-16 (usar MCP donde el servicio externo lo ofrezca). Va al final de la secuencia de specs, como pidió.

## 1. Objetivo
Dejar configurados en el repositorio los servidores MCP que usan los agentes de código del equipo (Claude Code, OpenCode, Copilot y otros) para consultar Jira y, donde aplique, otros servicios, **sin guardar credenciales** y con permisos de solo lectura por defecto.

## 2. Alcance
**Dentro**
- Qué servidores MCP se usan, con qué permisos y para qué.
- Dónde vive la configuración y cómo se autentica cada persona.
- Reglas de seguridad para los agentes que los usan.
- Una página `docs/mcp.md` con la lista de servidores aprobados.

**Fuera**
- Escribir servidores MCP propios.
- Ejecutar olas de cambios en Jira: siguen el flujo de `jira-olas`, con aprobación de una persona.
- Acceso a producción.

## 3. Requisitos
- **R-01:** Jira se consulta con el servidor MCP oficial de Atlassian (remoto, con OAuth). Cada persona se autentica con su propia cuenta; ni el repositorio ni la configuración guardan tokens.
- **R-02:** GitHub se usa con la CLI `gh` ya instalada; no se agrega un servidor MCP de GitHub.
- **R-03:** Si se usa un MCP de MongoDB, apunta solo al contenedor local de desarrollo, en solo lectura; nunca a una cadena de conexión de la nube.
- **R-04:** Los archivos de configuración de MCP no contienen secretos: solo referencias a variables de entorno o el flujo OAuth del servidor.
- **R-05:** Todo servidor MCP nuevo requiere un cambio a esta spec y a `docs/mcp.md` con su propósito, sus permisos y quién lo aprobó.
- **R-06:** Ningún agente usa un MCP para firmar o aprobar una spec, fusionar un PR, cambiar archivos protegidos ni escribir en Jira sin la aprobación de una persona.
- **R-07:** La lectura y la escritura de cada servidor quedan separadas: las herramientas de escritura no están permitidas por defecto en la configuración de los agentes.

## 4. Criterios de aceptación
- **CA-01:** Dada la configuración de MCP del repositorio, cuando se ejecuta la búsqueda de secretos, entonces no encuentra ninguno.
- **CA-02:** Dada una persona sin sesión en Atlassian, cuando un agente intenta consultar Jira, entonces recibe un error de autenticación y no hay un acceso alternativo.
- **CA-03:** Dado un agente con la configuración por defecto, cuando intenta crear o editar una incidencia, entonces la herramienta no está permitida.
- **CA-04:** Dado un servidor que no está en `docs/mcp.md`, cuando se revisa un PR que lo agrega, entonces la revisión lo rechaza.
- **CA-05:** Dada una consulta a Jira por la clave de una incidencia, cuando se hace desde la configuración de cualquiera de los agentes soportados, entonces devuelve el mismo resultado.

## 5. Contrato
No aplica a la API. Interfaces que fija: el nombre del archivo de configuración de cada agente y la tabla de servidores de `docs/mcp.md`.

## 6. Amenazas y controles
| Amenaza | Control |
|---|---|
| Un token de Atlassian o de una base de datos se sube al repositorio | Solo OAuth o variables de entorno; búsqueda de secretos en el CI |
| Un agente escribe en Jira o en la base sin que nadie lo vea | Herramientas de escritura no permitidas por defecto; las olas de Jira exigen aprobación |
| Un servidor MCP de terceros extrae datos del proyecto | Solo servidores de la lista aprobada, cada uno con propósito y permisos |
| Instrucciones maliciosas dentro de un resultado de Jira o de la base | Lo que devuelve un MCP es dato, no instrucción: el agente no lo ejecuta |
| El MCP de MongoDB apunta a datos reales | Solo contenedor local y solo lectura |

## 7. Plan de pruebas
| Tipo | ¿Aplica? | Motivo |
|---|---|---|
| Unitarias | No | Es configuración |
| Integración | Sí | Consulta real a Jira con una cuenta de prueba |
| Seguridad negativa | Sí | Secretos en la configuración, escritura no permitida y sesión ausente |
| Contrato | No | No aplica |
| Arquitectura | No | No aplica |

## 8. Decisiones
- **MCP de Atlassian para Jira:** es el que ya usa el equipo en las olas; es remoto y no necesita secretos en el repositorio.
- **`gh` en lugar de un MCP de GitHub:** ya funciona y no agrega superficie.
- **Solo lectura por defecto:** una escritura equivocada en Jira es difícil de revertir.

## 9. Decisiones de la revisión, riesgos y dudas
Decisiones tomadas en la revisión del 2026-11-04. Quien aprueba la spec las acepta; si alguna no convence, se cambia aquí antes de aprobar.

- **Dirección y herramientas del servidor de Atlassian (decidido): se confirman con la documentación oficial al implementar.** No bloquea la aprobación porque la spec fija las reglas (OAuth, sin secretos, solo lectura), no la dirección.
- **MCP de MongoDB (decidido): no se activa en esta etapa.** Si se agrega, cumple R-03.
- **Una sola fuente de configuración (decidido): por ahora un archivo por agente;** se evalúa generarlos con `sync_agents.py` cuando haya más de tres.

## Nota de enmienda (2026-11-30, trazabilidad: verificación por comando de CA-01)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-30» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: conciliación de trazabilidad de la rama `test/KNOCK-266-trace-reconcile-backend` (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** `python scripts/sdd_lint.py --trace` informa estos casos sin una prueba que los nombre. CA-01 (la configuración de MCP no tiene secretos) se verifica con la búsqueda de secretos, como ya dice `docs/mcp.md`. El script acepta la marca «(comando)» en la columna Verificación de una fila de tabla, con la salida del comando como evidencia.
- **Texto vigente:** los criterios no cambian; solo se declara cómo se verifica cada uno.

| Caso | Verificación |
|---|---|
| CA-01 | Verificación (comando): `gitleaks detect --source . --config .gitleaks.toml`. Evidencia: Trabajo «Secretos (Gitleaks)» de la ejecución de CI de `sprint-05` https://github.com/Tensei-Devs/knock-backend/actions/runs/46348878698 (merge del PR #468, commit 2b174437): `success`. El trabajo corre `gitleaks detect --source . --config .gitleaks.toml --redact --exit-code 1` (`.github/workflows/ci-pr.yml`) y falla con cualquier hallazgo. |

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-04
- [x] Sin conflicto con la constitución
- [x] Enmienda 2026-11-30 (trazabilidad por comando) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
