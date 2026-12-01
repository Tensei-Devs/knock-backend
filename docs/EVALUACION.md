# Evaluación del backend: respuestas verificadas

Fecha: 2026-12-01. Base: rama `sprint-05` en el commit `5af3f64b`. La rama `main` está en `7999c4ea` (segundo lote, promovido por #490) y **todavía no se despliega**: ese push no lanzó `ci-deploy`. El ambiente dev de Azure ejecuta `fb710d09` (despliegue automático del 30-nov, corrida 46400310845). `sprint-05` lleva 12 commits que no están en `main` y 28 que no están en lo desplegado (`git rev-list --count`). Cada respuesta indica dónde se comprueba y dice también lo que **no** hay. Lo que no se pudo medir dice «sin medir».

Comprobado en vivo el 30-nov, sin sesión: `/health`, `/health/ready` y `/api/v1/oficios` responden 200 por el gateway; `/api/v1/me` y `/swagger`, 401. Los flujos con sesión no se probaron contra Azure.

## Pendiente de despliegue y de `main`

| Qué | Estado |
|---|---|
| Moderación del chat y bloqueo desde la conversación (specs 031 y 066), App Check en observación (065), sugerencia de oficio con foto (067), límites de precio configurables, eventos de la bandeja sin destino, borrado de datos y archivos al eliminar la cuenta, SBOM CycloneDX | Código presente en `fb710d09`, la imagen que corre en dev (se comprobó que los archivos están en ese commit). Qué interruptores están encendidos en Azure: ver las filas de IA y moderación |
| Almacén de exportación de datos (#481), puertos reales del asistente (#484), almacén de verificación de identidad (#486) y correcciones de seguridad de SonarCloud (#487) | En `main` (`7999c4ea`), **sin desplegar** |
| Colonias de todo México (#491), búsqueda (#492), marca de técnico (#496) y fotos descifradas en el panel (#497) | En `sprint-05`; sin llegar a `main` ni a dev |
| Scripts de `db/` | Se aplican a mano: el pipeline de despliegue no los ejecuta. El 30-nov se aplicaron 45 sin errores (registro del equipo) |

## Infraestructura y despliegue

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Nube | Microsoft Azure: Container Apps, DocumentDB (API de MongoDB), Redis, Blob Storage, Key Vault, Container Registry, Application Insights y tres cuentas de IA creadas con Terraform el 30-nov: Content Safety, AI Vision (F0) y Azure OpenAI (S0, implementación `asistente` con `gpt-5.1`). | `deploy/` |
| ¿Está desplegado? | Sí, en el ambiente dev: gateway, identity, messaging y market con la imagen `fb710d09` (`7999c4ea` en `main` aún no se despliega). | `deploy/apps/main.tf` |
| Servicios externos fuera de Azure | Firebase Authentication de Google (acceso por celular). Firebase Cloud Messaging está en el código, con los avisos push apagados. GitHub para el repositorio y el CI, y Jira para la gestión. | `src/`, `deploy/apps/main.tf` |
| Arquitectura | Microservicios: tres servicios (Identity, Messaging y Market) detrás de un API Gateway con YARP; cada servicio tiene su propia base de datos. | `src/`, `specs/001` |
| Instancias | Dev: máximo 1 réplica por aplicación y escala a cero; Redis fija en 1 (consultado en Azure el 30-nov). El perfil de evaluación define 2 réplicas por servicio y **no está aplicado**. | `deploy/apps/envs/`, `deploy/apps/main.tf` |
| Load balancer | El ingreso integrado de Container Apps reparte entre réplicas; no hay un balanceador aparte y con una sola réplica no hay reparto. | `deploy/modules/service/` |
| IaC | Terraform (`deploy/infra`, `deploy/database`, `deploy/apps`, `deploy/edge` y `deploy/modules`). El pipeline de despliegue no ejecuta `terraform apply`. El 30-nov se aplicaron a mano `deploy/infra` y, en `deploy/apps`, solo Content Safety. | `deploy/`, `.github/workflows/ci-deploy.yml` |
| SSL/TLS | HTTPS termina en el ingreso de Container Apps y HTTP responde 301 a HTTPS. El 30-nov el gateway de dev **ya envía** `Strict-Transport-Security`. Dev sigue corriendo como `Development`; Redis va sin TLS en la red interna. | `src/Knock.Hosting/Security/`, `deploy/apps/variables.tf` |
| CDN de imágenes | **No hay CDN desplegado.** El módulo de Front Door existe, pero la suscripción lo rechazó. | `docs/memoria/2026-11-21-KNOCK-296-cdn-no-desplegado.md` |
| Observabilidad | Application Insights, Log Analytics, una alerta métrica de peticiones fallidas, OpenTelemetry y registros con Serilog con redacción de datos sensibles. No se ha comprobado que la alerta se dispare. | `deploy/modules/shared/`, `src/Knock.Hosting/` |
| IA en el producto | Asistente sobre Azure OpenAI: el recurso existe, pero el interruptor sigue **apagado en las aplicaciones** (responde con plantillas). Sugerencia de oficio con foto sobre Azure AI Vision: código en la imagen desplegada, apagada en las aplicaciones. No es un agente autónomo y no se entrena un modelo propio (ningún proyecto referencia ML.NET). | `deploy/apps/main.tf`, `src/Knock.Market.Api/` |
| Moderación | Content Safety está **configurado y habilitado en Market y en Mensajería** de dev (configuración consultada el 30-nov). No se ha probado en vivo que una foto válida se confirme ni que una indebida se rechace. El código de la moderación de los mensajes del chat está en la imagen desplegada (`fb710d09`); su funcionamiento en vivo no se probó. | `src/Knock.Market.Api/Modules/Moderation/`, `src/Knock.Messaging.Api/appsettings.Development.json` |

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
| Versionamiento | La API se versiona por ruta (`/api/v1`). El CI exige la etiqueta de puntos en cada PR, pero **todavía no hay etiquetas de Git, releases ni versiones `X.Y.Z`**: las imágenes se etiquetan con el SHA. El registro de versiones desplegadas ya tiene las filas de `7087f375` y `fb710d09`; `7999c4ea` figura como pendiente de desplegar. Se comprobó que el repositorio no tiene etiquetas de Git (consulta a la API de GitHub el 1-dic). | `specs/012`, `docs/VERSIONES_DESPLEGADAS.md` |
| Tiempo real | Chat con SignalR. | `src/Knock.Messaging.Api/Modules/Chat/` |

## Seguridad y flujo de trabajo

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Herramientas en CI | Gitleaks, Semgrep, Checkov, Trivy, Dockle, ZAP baseline, OSV-Scanner, auditoría de paquetes NuGet, revisión de dependencias, oasdiff, jscpd, actionlint, SBOM CycloneDX y Stryker (informativo, no bloquea). El único check requerido en `main` es `gate`. | `.github/workflows/` |
| Herramientas en CD | Al pasar el CI de `main`: acceso OIDC sin secretos guardados, Trivy, Dockle, imágenes etiquetadas con el SHA, actualización de Container Apps y pruebas de humo. Los despliegues de `7087f375` (28-nov, corrida 46178520492) y `fb710d09` (30-nov, corrida 46400310845) siguieron este camino, con humo en verde. Existe además una reversión manual con el entorno `evaluacion`. | `.github/workflows/ci-deploy.yml` |
| CodeQL | **No se usa.** La configuración por omisión de GitHub no está activada y los análisis de code scanning revisados (los 100 más recientes) son todos de Semgrep. Fue una decisión del equipo (KNOCK-64). `codeql-action` aparece en el CI solo para subir el resultado de Semgrep. | `docs/QA_DEVSECOPS.md` §3.1, `.github/workflows/ci-pr.yml` |
| SonarCloud | Analiza `main`. Último análisis: `fb710d09` (30-nov 10:31 UTC; consulta de lectura a la API pública el 1-dic). Seguridad **E** (8 vulnerabilidades), fiabilidad **A** (0 errores), mantenibilidad **A**, cobertura **90.2 %** (líneas 94.4 %, ramas 81.6 %), duplicación 0.8 % y puerta de calidad en **rojo** por la calificación de seguridad del código nuevo (C). Es una medición distinta de la cobertura combinada del CI (ver «Pruebas»): no se comparan. Las correcciones posteriores (#487 y lo que siga) no se han analizado hasta que lleguen a `main` y se vuelva a analizar. | `.github/workflows/sonarcloud.yml` |
| Ajustes de GitHub | Secret scanning, push protection, actualizaciones de seguridad de Dependabot y reporte privado de vulnerabilidades **activos**; sin alertas de Dependabot abiertas (consultado el 30-nov). | Ajustes del repositorio, `.github/dependabot.yml` |
| Porcentaje de seguridad | No existe una norma que dé un porcentaje. **Estimación propia sobre una lista corta:** 18 de 21 controles (cerca del 86 %). La matriz amplia del equipo (52 controles tomados de OWASP ASVS y MASVS, backend y móvil) daba **62 %** el 27-nov y no se ha recalculado. | Fila siguiente |
| Controles de la estimación | **Presentes (18):** SAST, DAST pasivo, escaneo de secretos en CI, Key Vault, análisis de dependencias, escaneo de contenedores, escaneo de IaC, validación de entradas, JWT con revocación, autorización por recurso, límite de peticiones, TLS, encabezados, redacción de registros, `main` protegida, secret scanning, push protection y actualizaciones de seguridad. **Faltan o están incompletos (3):** inventario firmado (hay SBOM en el CI, sin firma de imágenes), DAST activo y WAF. | `.github/`, `src/`, `deploy/` |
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

Contados en los tres contratos OpenAPI por servicio (`docs/openapi.v1.json` para Market, `openapi.identity.v1.json` y `openapi.messaging.v1.json`) y en el contrato público.

| Dato | `5af3f64b` (`sprint-05`) | `7999c4ea` (`main`, sin desplegar) | `fb710d09` (dev) |
|---|---|---|---|
| Operaciones en los contratos | 170 | 168 | 167 |
| De negocio | 148 (Market 80, Identity 53, Messaging 15) | 147 (Market 80, Identity 52, Messaging 15) | 147 (Market 80, Identity 52, Messaging 15) |
| Internas entre servicios | 20 | 19 | 18 |
| `/health` | 2 | 2 | 2 |
| Contrato público que consume la app | 147 | 146 | 146 |

Fuera de esa cuenta: `/health` del gateway, `/health/ready` y el hub `/hubs/chat`. Que una ruta exista no significa que su función esté habilitada. La matriz del lado de la app cuenta 162 operaciones: 158 del contrato que la app tiene guardado y 4 que solo están en el contrato público del backend; no es la misma cuenta.

**¿Endpoints sin spec?** Medido el 30-nov sobre `5adb844c` (147 rutas de negocio; **sin medir** sobre `5af3f64b`): aparecían citadas en algún `spec.md`. La comprobación es una búsqueda por texto (sin distinguir el método HTTP): no demuestra que cada spec sea anterior a su endpoint.

La comparación del Excel de endpoints con los contratos se hizo el 26-nov sobre `75d5ad0e` y no se repitió (sin medir). En ella quedó sin implementar `GET /colonias` (lista pública de colonias), que ninguna spec define.

## Trazabilidad

`python scripts/sdd_lint.py --trace <ID>` sobre `5af3f64b`, spec por spec (1-dic). Comprueba que exista una prueba que cite el criterio por su nombre: **no** comprueba que esa prueba pase ni que cubra todo el criterio.

| Grupo | Specs | Criterios o casos | Con prueba | Se verifican con un comando | Sin prueba |
|---|---|---|---|---|---|
| Numeradas | 67 | 1283 | 1211 | 27 | 45 |
| Defectos (`BUG-*`) | 5 | 32 | 20 | 11 | 1 |
| Históricas (`_legacy`, sin las 2 reemplazadas) | 24 | 250 | 41 | 44 | 165 |

Las históricas usan una convención de nombres anterior. Los criterios numerados sin prueba son los que la traza no encuentra por nombre; varios son de infraestructura o de proceso.

## Pruebas

Las suites de unitarias (3528), rendimiento (48), arquitectura (70) y contrato (55) se corrieron también en local el 1-dic sobre `5af3f64b` con las mismas cifras que el CI. Integración, seguridad y base de datos necesitan Docker, que no se usó en local: sus cifras son de la corrida `ci-pr` 46575150103 (push de `sprint-05` en `5af3f64b`, `gate` en verde), sin fallos ni pruebas omitidas.

| Tipo | Pruebas | Proyecto |
|---|---|---|
| Unitarias | 3528 | `tests/UnitTest` |
| Rendimiento (categoría `Performance`, sin cobertura) | 48 | `tests/UnitTest` |
| Integración | 1450 | `tests/IntegrationTest` |
| Seguridad | 686 | `tests/SecurityTest` |
| Base de datos | 295 | `tests/DatabaseTest` |
| Arquitectura | 70 | `tests/ArchitectureTest` |
| Contrato | 55 | `tests/ContractTest` |
| **Total** | **6132** | |

Cobertura combinada del CI: **76.2 % de líneas y 66.7 % de ramas** (mínimos: 60 % y 50 %). SonarCloud mide aparte 90.2 % sobre `fb710d09`. Ninguna de las dos es comparable con el 82.9 % del 26-nov: desde entonces la medición incluye más código (semillas de demostración y almacenes que antes no se contaban).

**Mutación (Stryker):** informativa, no bloquea; en esa corrida no se ejecutó. No hay una puntuación del proyecto completo (sin medir). Además existen pruebas de humo en `tests/smoke/` y guiones k6 en `tests/perf/`, que el CI no ejecuta; no hay resultados de carga (sin medir).

## Avance del proyecto

| Dato | Cifra | Cómo se comprobó |
|---|---|---|
| PR fusionados desde el 10-nov | 423 (310 hacia `sprint-05`, 75 a `sprint-04`, 22 a `develop`, 7 a `release`, 6 a `main`, 3 a otras ramas) | `gh pr list --state merged`, 1-dic |
| PR fusionados desde el inicio (4-nov) | 465 | Misma consulta |
| Specs | 98 archivos `spec.md` (67 numeradas, 5 `BUG-*`, 26 históricas) | `specs/` |
| Jira, Sprint 5 | 70 tarjetas: 56 terminadas y 14 abiertas | Consulta de lectura, 1-dic |
| Jira, cerradas desde el 10-nov | 127 | Consulta de lectura, 1-dic |
