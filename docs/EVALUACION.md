# Evaluación del backend: respuestas verificadas

Fecha: 2026-11-30. Base: rama `sprint-05` en el commit `5adb844c`. La rama `main` y el ambiente dev de Azure están en `7087f375` (despliegue automático del 28-nov), **149 commits por detrás**. Todo lo marcado como **pendiente de `main`** está integrado en `sprint-05` y todavía no está desplegado. Cada respuesta indica dónde se comprueba y dice también lo que **no** hay.

Comprobado en vivo el 30-nov, sin sesión: `/health`, `/health/ready` y `/api/v1/oficios` responden 200 por el gateway; `/api/v1/me` y `/swagger`, 401. Los flujos con sesión no se probaron contra Azure.

## Pendiente de `main`

| Qué | Estado |
|---|---|
| Moderación del chat y bloqueo desde la conversación (specs 031 y 066) | En `sprint-05`; la imagen desplegada no los tiene |
| App Check en modo de observación en el gateway (spec 065) | En `sprint-05`; sin desplegar |
| Sugerencia de oficio a partir de una foto con Azure AI Vision (spec 067) | En `sprint-05`; la cuenta de Azure existe y la función está apagada en las aplicaciones |
| Límites de precio configurables, eventos de la bandeja sin destino y borrado de datos y archivos al eliminar la cuenta | En `sprint-05`; sin desplegar |
| SBOM CycloneDX en el CI y correcciones de SonarCloud | En `sprint-05`; sin llegar a `main` |
| Scripts nuevos de `db/` | Se aplican a mano: el pipeline de despliegue no los ejecuta |

## Infraestructura y despliegue

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Nube | Microsoft Azure: Container Apps, DocumentDB (API de MongoDB), Redis, Blob Storage, Key Vault, Container Registry, Application Insights y tres cuentas de IA creadas con Terraform el 30-nov: Content Safety, AI Vision (F0) y Azure OpenAI (S0, implementación `asistente` con `gpt-5.1`). | `deploy/` |
| ¿Está desplegado? | Sí, en el ambiente dev: gateway, identity, messaging y market con la imagen `7087f375`. | `deploy/apps/main.tf` |
| Servicios externos fuera de Azure | Firebase Authentication de Google (acceso por celular). Firebase Cloud Messaging está en el código, con los avisos push apagados. GitHub para el repositorio y el CI, y Jira para la gestión. | `src/`, `deploy/apps/main.tf` |
| Arquitectura | Microservicios: tres servicios (Identity, Messaging y Market) detrás de un API Gateway con YARP; cada servicio tiene su propia base de datos. | `src/`, `specs/001` |
| Instancias | Dev: máximo 1 réplica por aplicación y escala a cero; Redis fija en 1 (consultado en Azure el 30-nov). El perfil de evaluación define 2 réplicas por servicio y **no está aplicado**. | `deploy/apps/envs/`, `deploy/apps/main.tf` |
| Load balancer | El ingreso integrado de Container Apps reparte entre réplicas; no hay un balanceador aparte y con una sola réplica no hay reparto. | `deploy/modules/service/` |
| IaC | Terraform (`deploy/infra`, `deploy/database`, `deploy/apps`, `deploy/edge` y `deploy/modules`). El pipeline de despliegue no ejecuta `terraform apply`. El 30-nov se aplicaron a mano `deploy/infra` y, en `deploy/apps`, solo Content Safety. | `deploy/`, `.github/workflows/ci-deploy.yml` |
| SSL/TLS | HTTPS termina en el ingreso de Container Apps y HTTP responde 301 a HTTPS. El 30-nov el gateway de dev **ya envía** `Strict-Transport-Security`. Dev sigue corriendo como `Development`; Redis va sin TLS en la red interna. | `src/Knock.Hosting/Security/`, `deploy/apps/variables.tf` |
| CDN de imágenes | **No hay CDN desplegado.** El módulo de Front Door existe, pero la suscripción lo rechazó. | `docs/memoria/2026-11-21-KNOCK-296-cdn-no-desplegado.md` |
| Observabilidad | Application Insights, Log Analytics, una alerta métrica de peticiones fallidas, OpenTelemetry y registros con Serilog con redacción de datos sensibles. No se ha comprobado que la alerta se dispare. | `deploy/modules/shared/`, `src/Knock.Hosting/` |
| IA en el producto | Asistente sobre Azure OpenAI: el recurso existe, pero el interruptor sigue **apagado en las aplicaciones** (responde con plantillas). Sugerencia de oficio con foto sobre Azure AI Vision: código en `sprint-05`, apagada y pendiente de `main`. No es un agente autónomo y no se entrena un modelo propio (ningún proyecto referencia ML.NET). | `deploy/apps/main.tf`, `src/Knock.Market.Api/` |
| Moderación | Content Safety está **configurado y habilitado en Market y en Mensajería** de dev (configuración consultada el 30-nov). No se ha probado en vivo que una foto válida se confirme ni que una indebida se rechace. La moderación de los mensajes del chat es de `sprint-05` y está pendiente de `main`. | `src/Knock.Market.Api/Modules/Moderation/`, `src/Knock.Messaging.Api/appsettings.Development.json` |

## Datos y caché

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Bases de datos | Azure DocumentDB (API de MongoDB) y Redis; ambas NoSQL. DocumentDB tiene acceso de red público, registrado como excepción. | `db/`, `deploy/database/`, `security/exceptions.yaml` |
| Redis y JWT | No se guarda el JWT. Redis guarda las sesiones canceladas (`sid`) para que se rechacen. | `src/Knock.Gateway/Hosting/RevokedSessions.cs` |
| Logout | `POST /api/v1/auth/logout` cancela la sesión. | `src/Knock.Identity.Api/Modules/Sesiones/` |
| Caché | Memoria del servicio, Redis y encabezados de caché en las respuestas que lo permiten; las privadas usan `no-store`. | `src/`, `docs/endpoints.md` |
| Rate limit | Límites de peticiones en el gateway y en los servicios, con contador en Redis. | `docs/rate-limit-matrix.md`, `src/Knock.Hosting/RateLimiting/` |
| Paginación | Por cursor (`cursor` y `nextCursor`); algunas listas acotadas no se paginan y lo justifica su spec. | `docs/openapi.publico.v1.json`, `docs/endpoints.md` |
| Índices y optimización | Simples, compuestos, únicos, parciales, TTL y geoespaciales (`2dsphere`). No se midieron planes de consulta de forma general. | `db/` |
| Serializador JSON | `System.Text.Json`. | `src/` |
| Compresión | Compresión JSON en Identity, Market y Mensajería; excluye `/api/v1/auth`, el panel en Identity, y el hub y las rutas internas en Mensajería. **El gateway no comprime.** | `src/Knock.Hosting/Http/JsonCompressionMiddleware.cs` |
| Middleware | Correlación, encabezados de seguridad, CORS, límite de cuerpo, redacción de registros, límites de peticiones y validación del token. | `src/Knock.Hosting/`, `src/*/Hosting/` |
| Versionamiento | La API se versiona por ruta (`/api/v1`). El CI exige la etiqueta de puntos en cada PR, pero **todavía no hay etiquetas de Git, releases ni versiones `X.Y.Z`**: las imágenes se etiquetan con el SHA. El registro de versiones desplegadas aún no tiene la fila de `7087f375`. | `specs/012`, `docs/VERSIONES_DESPLEGADAS.md` |
| Tiempo real | Chat con SignalR. | `src/Knock.Messaging.Api/Modules/Chat/` |

## Seguridad y flujo de trabajo

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Herramientas en CI | Gitleaks, Semgrep, Checkov, Trivy, Dockle, ZAP baseline, OSV-Scanner, auditoría de paquetes NuGet, revisión de dependencias, oasdiff, jscpd, actionlint, SBOM CycloneDX (pendiente de `main`) y Stryker (informativo, no bloquea). El único check requerido en `main` es `gate`. | `.github/workflows/` |
| Herramientas en CD | Al pasar el CI de `main`: acceso OIDC sin secretos guardados, Trivy, Dockle, imágenes etiquetadas con el SHA, actualización de Container Apps y pruebas de humo. El despliegue de `7087f375` siguió este camino. Existe además una reversión manual con el entorno `evaluacion`. | `.github/workflows/ci-deploy.yml` |
| CodeQL | **No se usa.** La configuración por omisión de GitHub no está activada y los análisis de code scanning revisados (los 100 más recientes) son todos de Semgrep. Fue una decisión del equipo (KNOCK-64). `codeql-action` aparece en el CI solo para subir el resultado de Semgrep. | `docs/QA_DEVSECOPS.md` §3.1, `.github/workflows/ci-pr.yml` |
| SonarCloud | Analiza `main`. Resultado de `7087f375` (consultado el 30-nov): seguridad **E** (32 vulnerabilidades), fiabilidad **D** (3 errores), mantenibilidad **A**, cobertura 75.6 % y duplicación 0.9 %. Las correcciones están en `sprint-05`; la calificación no cambia hasta que lleguen a `main` y se vuelva a analizar. | `.github/workflows/sonarcloud.yml` |
| Ajustes de GitHub | Secret scanning, push protection, actualizaciones de seguridad de Dependabot y reporte privado de vulnerabilidades **activos**; sin alertas de Dependabot abiertas (consultado el 30-nov). | Ajustes del repositorio, `.github/dependabot.yml` |
| Porcentaje de seguridad | No existe una norma que dé un porcentaje. **Estimación propia sobre una lista corta:** 18 de 21 controles (cerca del 86 %). La matriz amplia del equipo (52 controles tomados de OWASP ASVS y MASVS, backend y móvil) daba **62 %** el 27-nov y no se ha recalculado. | Fila siguiente |
| Controles de la estimación | **Presentes (18):** SAST, DAST pasivo, escaneo de secretos en CI, Key Vault, análisis de dependencias, escaneo de contenedores, escaneo de IaC, validación de entradas, JWT con revocación, autorización por recurso, límite de peticiones, TLS, encabezados, redacción de registros, `main` protegida, secret scanning, push protection y actualizaciones de seguridad. **Faltan o están incompletos (3):** inventario firmado (hay SBOM en `sprint-05`, sin firma de imágenes), DAST activo y WAF. | `.github/`, `src/`, `deploy/` |
| DAST | ZAP baseline **pasivo** contra la pila local del CI, en dos pasadas: 3 URL sin sesión y 86 URL con rutas con y sin sesión de prueba; 0 fallos y 0 avisos, con 1 regla ignorada por una excepción registrada (corrida 46363442297). No hay escaneo activo ni contra la nube. | `security/exceptions.yaml`, `security/zap-rules.tsv` |
| OWASP | Hay modelo de amenazas, una tabla de OWASP API Security Top 10 con control y prueba, y una prueba de arquitectura (en `sprint-05`) que exige que cada ruta declare su autorización. No equivale a una auditoría externa. | `docs/modelo-de-amenazas.md`, `docs/QA_DEVSECOPS.md` §4 |
| ¿Nivel bancario o fintech? | **No.** No hay pentest, WAF activo, DAST activo ni firma de imágenes, y la base de datos tiene acceso de red público. | — |
| ¿Vulnerabilidades críticas? | No se conoce ninguna. Hay 1 alerta de code scanning abierta (Semgrep, severidad `error`, en `scripts/hooks/knock_guard.py`), registrada como falso positivo. En la corrida 46363442297, Semgrep dio 0 hallazgos (155 reglas, 2834 archivos), Gitleaks no encontró secretos y Checkov no tuvo comprobaciones fallidas. SonarCloud reporta en `main` las vulnerabilidades de su fila. Esto no equivale a un pentest. | CI, `security/exceptions.yaml` |
| MCP | Atlassian (Jira). El producto no expone MCP. | `.mcp.json`, `docs/mcp.md` |
| Agentes de IA (desarrollo) | 7 definiciones en `.agents/agents` (replicadas en `.claude` y `.github`) y 11 en `.opencode/agents`. | `.agents/`, `.opencode/` |
| Skills | 17 en `.agents/skills` y 25 en `.opencode/skills`. | `.agents/`, `.opencode/` |
| Memoria del proyecto | `Memoria.md` y una entrada por tarea en `docs/memoria/`. | `Memoria.md`, `docs/memoria/` |
| Specs | 98 archivos `spec.md`: 67 numeradas, 5 de defectos (`BUG-*`) y 26 históricas en `_legacy` (2 de ellas reemplazadas). Ver «Trazabilidad». | `specs/` |

## Endpoints

Contados en los tres contratos OpenAPI por servicio.

| Dato | `5adb844c` (`sprint-05`, pendiente de `main`) | `7087f375` (`main`, desplegado) |
|---|---|---|
| Operaciones en los contratos | 167 | 162 |
| De negocio | 147 (Market 80, Identity 52, Messaging 15) | 143 (Market 79, Identity 49, Messaging 15) |
| Internas entre servicios | 18 | 17 |
| `/health` | 2 | 2 |
| Contrato público que consume la app | 146 | 142 |

Fuera de esa cuenta: `/health` del gateway, `/health/ready` y el hub `/hubs/chat`. Que una ruta exista no significa que su función esté habilitada.

**¿Endpoints sin spec?** Las 147 rutas de negocio aparecen citadas en algún `spec.md`. La comprobación es una búsqueda por texto (sin distinguir el método HTTP): no demuestra que cada spec sea anterior a su endpoint.

La comparación del Excel de endpoints con los contratos se hizo el 26-nov sobre `75d5ad0e` y no se repitió. En ella quedó sin implementar `GET /colonias` (lista pública de colonias), que ninguna spec define.

## Trazabilidad

`python scripts/sdd_lint.py --trace <ID>` sobre `5adb844c`, spec por spec. Comprueba que exista una prueba que cite el criterio por su nombre: **no** comprueba que esa prueba pase ni que cubra todo el criterio.

| Grupo | Specs | Criterios o casos | Con prueba | Se verifican con un comando | Sin prueba |
|---|---|---|---|---|---|
| Numeradas | 67 | 1267 | 1195 | 27 | 45 |
| Defectos (`BUG-*`) | 5 | 32 | 20 | 11 | 1 |
| Históricas (`_legacy`, sin las 2 reemplazadas) | 24 | 250 | 41 | 44 | 165 |

Los criterios numerados sin prueba están en las specs 001, 004, 005, 008, 009, 010, 012, 013, 014, 019, 020, 024, 032, 038, 043, 051 y 052; varios son de infraestructura o de proceso. Las históricas usan una convención de nombres anterior.

## Pruebas

Corrida 46372978262 (`5adb844c`), sin fallos ni pruebas omitidas en las suites citadas.

| Tipo | Pruebas | Proyecto |
|---|---|---|
| Unitarias | 3450 | `tests/UnitTest` |
| Rendimiento (categoría `Performance`, sin cobertura) | 48 | `tests/UnitTest` |
| Integración | 1444 | `tests/IntegrationTest` |
| Seguridad | 684 | `tests/SecurityTest` |
| Base de datos | 294 | `tests/DatabaseTest` |
| Arquitectura | 70 | `tests/ArchitectureTest` |
| Contrato | 52 | `tests/ContractTest` |
| **Total** | **6042** | |

Cobertura combinada: **73.0 % de líneas y 62.1 % de ramas** (mínimos del CI: 60 % y 50 %). No es comparable con el 82.9 % del 26-nov: desde entonces la medición incluye más código (semillas de demostración y almacenes que antes no se contaban).

**Mutación (Stryker):** informativa, no bloquea; no hay una puntuación del proyecto completo. Además existen pruebas de humo en `tests/smoke/` y guiones k6 en `tests/perf/`, que el CI no ejecuta.

La medición del 26-nov de «endpoints sin cada tipo de prueba» buscaba la ruta escrita completa y sobrestimaba las faltas, así que se retiró. Una revisión manual del 27-nov de las 7 rutas que parecían no tener ninguna encontró pruebas para las 7.
