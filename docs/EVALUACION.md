# Evaluación del backend: respuestas verificadas

Fecha: 2026-12-04. `main` está en `d5a34680` (#545) y desplegada en el ambiente dev de Azure. Las cifras de pruebas y endpoints se midieron sobre ese commit y su CI (`ci-pr` 47306418895); la trazabilidad de specs sigue siendo la de `4069be4b` (2-dic). Cada respuesta indica dónde se comprueba y dice también lo que **no** hay. Lo que no se pudo medir dice «sin medir».

La matriz con las 34 preguntas de backend, su estado anterior y el actual está en `docs/evaluacion/matriz-backend.md`, y las tareas del cierre con su evidencia en `docs/evaluacion/cierre-tareas.md`.

## Índice de auditoría (punto de entrada)

Una fila por pregunta del cuestionario del profesor, en su orden (`B01` a `B34`; las móviles `M01` a `M26` están en `docs/EVALUACION.md` de `knock-frontend`). El índice dice **dónde comprobar**; la respuesta con cifras está en las secciones de abajo. Comprueba siempre en el código y en el ambiente: una spec aprobada no demuestra que el control actúe. Lo que no actúa está en `docs/evaluacion/brechas-conocidas.md`.

**Cómo medir lo que cambia** (anota SHA y fecha):

| Dato | Comando |
|---|---|
| Cifras del repositorio (endpoints, pruebas estáticas, agentes, skills, memoria, réplicas por entorno) | `python docs/evaluacion/generar_evidencia.py --gh --sonar` → `docs/evaluacion/generado/cifras.md` |
| Endpoints con su spec y sus pruebas | El mismo comando → `docs/evaluacion/generado/endpoints.md` |
| Pruebas ejecutadas y cobertura | Última corrida verde: `gh run list -w ci-pr -s success -L 1`, `gh run view <id> --log` y el artefacto `api-reports` |
| Trazabilidad de una spec | `python scripts/sdd_lint.py --trace <ID>` |
| Excepciones de seguridad vigentes | `python scripts/ci/check_exceptions.py` y `security/exceptions.yaml` |
| Mapa de código (módulos, tipos, dependencias) | `python scripts/codemap.py` → `docs/architecture/CODEMAP.md` |
| Qué está desplegado y con cuántas réplicas | `az containerapp list -g rg-knock-dev --query "[].{app:name,imagen:properties.template.containers[0].image,min:properties.template.scale.minReplicas}" -o table` y `az containerapp replica list -g rg-knock-dev -n <app> -o table` |

**Pruebas en local** (SDK de `global.json`; integración, seguridad y base de datos necesitan Docker): `dotnet test tests/<UnitTest|ArchitectureTest|SecurityTest|IntegrationTest|DatabaseTest|ContractTest>`. Las pruebas de sesión revocada usan además el emulador de Firebase Auth (`FIREBASE_AUTH_EMULATOR_HOST`, proyecto `demo-knock`). En CI son los trabajos `build-test`, `test-integration`, `test-database`, `sast`, `sca`, `secrets`, `iac`, `container`, `dast`, `openapi-diff` y `sbom` de `.github/workflows/ci-pr.yml`; el requerido es `gate`.

**Interruptores** (`deploy/apps/variables.tf`; apagado, la función no actúa): `enable_content_safety`, `enable_azure_vision`, `enable_azure_openai`, `enable_curp_keyvault`, `enable_verification_storage`, `enable_export_storage`, `enable_oleadas`, `enable_push`, `enable_firebase_user_deletion`, `enable_app_check_observe`. Sus valores por ambiente están en `deploy/apps/envs/`. **Decisiones:** `docs/decisiones/ADR-001` a `ADR-008`.

| ID | Pregunta | Spec | Código y evidencia | Cómo comprobarlo |
|---|---|---|---|---|
| <a id="b01"></a>B01 | Nube usada | 005, ADR-003, ADR-006 | `deploy/infra/`, `deploy/apps/main.tf`, `deploy/modules/` | `az resource list -g rg-knock-dev -o table` |
| <a id="b02"></a>B02 | ¿Desplegado en la nube? | 005, 007 | `.github/workflows/ci-deploy.yml`, `docs/VERSIONES_DESPLEGADAS.md` | `curl https://<gateway>/health/ready`; `gh run list -w ci-deploy -L 3` |
| <a id="b03"></a>B03 | Servicios fuera de Azure | ADR-004, 015, 037, 065 | `src/Knock.Identity.Api/Modules/Sesiones/`, `src/Knock.Gateway/Hosting/AppCheck/` | Firebase (Auth, Messaging, App Check) en la consola del proyecto; GitHub, SonarCloud y Jira |
| <a id="b04"></a>B04 | Porcentaje de seguridad | 009 | Sección «Seguridad y flujo de trabajo»; `docs/QA_DEVSECOPS.md` | No hay norma que dé un porcentaje: comprobar control por control |
| <a id="b05"></a>B05 | Controles y faltantes OWASP | 009, 035 | `docs/modelo-de-amenazas.md`, `docs/QA_DEVSECOPS.md` §4, `src/Knock.Hosting/Security/`, `src/Knock.Hosting/Http/InputGuard.cs` | `dotnet test tests/SecurityTest`; faltan DAST activo y WAF |
| <a id="b06"></a>B06 | ¿Nivel bancario? | — | Sección «Decisiones, alcance, riesgos y pendientes» | Respuesta: no |
| <a id="b07"></a>B07 | Vulnerabilidades críticas | 009 | `security/exceptions.yaml` | Resultados de `sast`, `sca`, `secrets`, `container` en la última corrida; alertas en GitHub |
| <a id="b08"></a>B08 | Herramientas en CI | 007, 008 | `.github/workflows/ci-pr.yml`, `sonarcloud.yml` | `gh pr checks <n>` |
| <a id="b09"></a>B09 | Herramientas en CD | 007 | `.github/workflows/ci-deploy.yml` | `gh run view <id> --log` de `ci-deploy` (Trivy, Dockle, cosign, SBOM, humo) |
| <a id="b10"></a>B10 | Endpoints y sin spec | 002, 012 | `docs/openapi*.json`, `docs/endpoints.md` | `docs/evaluacion/generado/endpoints.md` |
| <a id="b11"></a>B11 | Agentes de IA (desarrollo) | 019 | `.agents/agents/` (canónica) y sus reflejos | `cifras.md`; no confundir con la IA del producto |
| <a id="b12"></a>B12 | Skills | 019 | `.agents/skills/` | `cifras.md` |
| <a id="b13"></a>B13 | `Memoria.md` | 004 | `Memoria.md`, `docs/memoria/` | `python scripts/memoria.py --help` |
| <a id="b14"></a>B14 | Pruebas unitarias | 008 | `tests/UnitTest/` | `dotnet test tests/UnitTest` |
| <a id="b15"></a>B15 | Pruebas de seguridad | 008, 009 | `tests/SecurityTest/` | `dotnet test tests/SecurityTest` |
| <a id="b16"></a>B16 | Pruebas de integración | 008 | `tests/IntegrationTest/` | `dotnet test tests/IntegrationTest` |
| <a id="b17"></a>B17 | Endpoints sin cada tipo de prueba | 008 | `docs/evaluacion/generado/endpoints.md` (heurística de citas) | Regenerar y revisar las filas con «—» |
| <a id="b18"></a>B18 | Otras pruebas | 008 | `tests/ArchitectureTest/`, `DatabaseTest/`, `ContractTest/`, `smoke/`, `perf/`, `MutationTest/` | Los k6 de `tests/perf/` y la mutación no bloquean |
| <a id="b19"></a>B19 | Instancias en la nube | 006, 034 | `deploy/apps/envs/*.tfvars` | `az containerapp replica list` (el archivo no es el estado desplegado) |
| <a id="b20"></a>B20 | Dónde hay caché | 010 | `CatalogCache`, `TechnicianReadCache`, `ProfileCache`, `PermisoCache`, ETag en `OficiosController`, `ZonasController` y `MeController` | Repetir un `GET /api/v1/oficios` con `If-None-Match` → 304 |
| <a id="b21"></a>B21 | Redis | 003, 010 | `src/Knock.Hosting/Redis/`, `src/Knock.Hosting/RateLimiting/RedisRequestCounter.cs` | `az containerapp show -g rg-knock-dev -n <redis>` |
| <a id="b22"></a>B22 | Cierre de sesión | 016, 018 | `LogoutController` (`POST /api/v1/auth/logout`) | Tras el logout, el mismo token responde 401 |
| <a id="b23"></a>B23 | MCP | 019 | `.mcp.json`, `docs/mcp.md` | Lectura de los archivos; el producto no expone MCP |
| <a id="b24"></a>B24 | Bases de datos | 003, ADR-002 | `db/`, `deploy/database/` | DocumentDB (API MongoDB) y Redis, ambas NoSQL |
| <a id="b25"></a>B25 | Optimización en base de datos | 003, 010 | Índices en `db/*.js` (compuestos, únicos, parciales, TTL, `2dsphere`) | `dotnet test tests/DatabaseTest`; en dev, `getIndexes()` y `explain()` con una cuenta autorizada |
| <a id="b26"></a>B26 | Balanceador | 006 | `deploy/modules/service/` (ingreso de Container Apps) | Reparte solo con dos o más réplicas: ver B19 |
| <a id="b27"></a>B27 | IaC | 005, ADR-003 | `deploy/` | `terraform -chdir=deploy/apps test`; `terraform plan` |
| <a id="b28"></a>B28 | SSL/TLS | 009, 035 | `src/Knock.Hosting/Security/SecurityHeadersMiddleware.cs` | `curl -sI https://<gateway>/health` (HSTS) y `curl -sI http://...` → 301 |
| <a id="b29"></a>B29 | Monolito o microservicios | 001, ADR-001 | `src/Knock.Gateway/` (YARP), `src/Knock.{Identity,Market,Messaging}.Api/` | `dotnet test tests/ArchitectureTest` |
| <a id="b30"></a>B30 | CDN de imágenes | 032, ADR-007 | `deploy/edge/` | **No desplegado:** la suscripción no admite Front Door |
| <a id="b31"></a>B31 | Observabilidad | 011, 035 | `src/Knock.Hosting/Observability/`, `src/Knock.Hosting/Logging/` | Application Insights del ambiente: peticiones y correlación (`CorrelationIdMiddleware`) |
| <a id="b32"></a>B32 | JWT con Redis | 016, 056 | `src/Knock.Gateway/Hosting/RevokedSessions.cs` | `dotnet test tests/SecurityTest` (sesión revocada); Redis guarda el `sid` cancelado, no el JWT |
| <a id="b33"></a>B33 | Caché, límites, middleware, paginación, índices, serializador, compresión | 002, 010 | `RateLimitingExtensions`, `GatewayRateLimits`, `*JsonSerializerContext`, `JsonCompressionMiddleware`, `docs/rate-limit-matrix.md`, `docs/MIDDLEWARES.md` | `curl -H "Accept-Encoding: gzip, br"` a una lista; 429 al pasar el límite |
| <a id="b34"></a>B34 | Versionamiento | 012 | Rutas `/api/v1`, etiqueta `puntos-*` por PR, `docs/VERSIONAMIENTO.md`, `docs/VERSIONES_DESPLEGADAS.md` | `git tag -l`; `gh pr view <n> --json labels` |

**IA del producto** (distinta de la de desarrollo): asistente (specs 024 y 052, `src/Knock.Market.Api/Modules/Assistant/`), sugerencia de oficio por foto (spec 067, Azure AI Vision) y moderación (spec 031, Content Safety y `lista-local.es-MX.txt`). No se entrena un modelo propio.

## Despliegue y comprobaciones del 3 y 4 de diciembre

| Qué | Estado |
|---|---|
| Despliegue de `main` | Identity, Mercado y Mensajería con `d5a34680`; el gateway con `33a3e4c1` (sin cambios de código entre ambos). `/health/ready` y `/api/v1/oficios` responden 200 |
| Terraform y base de datos | `deploy/apps` aplicado el 4-dic: 1 recurso agregado (rol de moderación de Identity), 1 modificado, 0 destruidos. `db/031` y `db/043-reportes` aplicados en la base de Identity |
| Moderación (cuenta de prueba, 4-dic) | Nombre de cuenta ofensivo → 422 y el nombre no cambia; reporte con descripción ofensiva → 422; reporte con descripción limpia → 201 (antes respondía 503) |
| Sesión revocada | Tras el cierre de sesión (204), el mismo token responde 401 en perfil, solicitudes y conversaciones |
| Chat | Una conexión rechazada respondía 500 (42 veces el 3-dic); desde `33a3e4c1` responde 401 |
| Caché y compresión | `If-None-Match` → 304; seis listas de más de 1 KB llegan con Brotli |
| Transporte | HTTP → 301; TLS 1.0 y 1.1 rechazados; HSTS y encabezados de seguridad presentes (3-dic) |
| Fotos de trabajos | Autorizar, publicar, revalidar, retirar y 404 comprobados en vivo sobre `55f76665` (recorrido 19 de 19) |
| Observabilidad | Log Analytics dejó de ingerir el 4-dic a las 04:34 UTC por el tope diario gratuito; no se cambió el tope. Los registros en vivo de los contenedores siguen disponibles |
| Errores del 3-dic sin cambio de código | 2 tiempos agotados de unos 5 s en `colonias/en-punto`, en una sola instancia, entre 100 peticiones en 48 h |
| Retención | Los 9 mecanismos de borrado automático comprobados en dev el 2-dic. **No hay copias de seguridad automáticas** |

## Infraestructura y despliegue

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Nube | Microsoft Azure: Container Apps, DocumentDB (API de MongoDB), Redis, Blob Storage, Key Vault, Container Registry, Application Insights y tres cuentas de IA creadas con Terraform el 30-nov: Content Safety, AI Vision (F0) y Azure OpenAI (S0, implementación `asistente` con `gpt-5.1`). | `deploy/` |
| ¿Está desplegado? | Sí, en el ambiente dev: Identity, Mercado y Mensajería con `d5a34680`; gateway con `33a3e4c1`. | `.github/workflows/ci-deploy.yml`, `docs/VERSIONES_DESPLEGADAS.md` |
| Servicios externos fuera de Azure | Firebase Authentication (acceso por celular), Firebase Cloud Messaging (avisos push) y Firebase App Check (modo de observación) de Google; Google Play para la distribución; GitHub para el repositorio y el CI, Jira para la gestión y SonarCloud para el análisis. | `src/`, `deploy/apps/main.tf` |
| Arquitectura | Microservicios: tres servicios (Identity, Messaging y Market) detrás de un API Gateway con YARP; cada servicio tiene su propia base de datos. | `src/`, `specs/001` |
| Instancias | Consultado en vivo el 4-dic: gateway, Identity, Messaging y Market con 2 réplicas; Redis fija en 1. Messaging se subió a 2 a mano para la evaluación: `envs/dev.tfvars` sigue en 1 y un `terraform apply` sin `-var replicas` lo devolvería a 1. | `deploy/apps/envs/`, `deploy/apps/main.tf` |
| Load balancer | El ingreso integrado de Container Apps reparte entre réplicas; no hay un balanceador aparte ni sesiones fijas. Chat con 2 réplicas de Messaging (4-dic): 12 de 12 conexiones recibieron el mensaje, repartidas 7 y 6, con reconexión e historial; en tableta, el técnico escribe y el cliente lee y contesta. Una app anterior a `app-v1.3.0-n4`, que negocia antes de abrir el WebSocket, falla 10 de 12 veces con 2 réplicas. | `deploy/modules/service/`, `src/Knock.Messaging.Api/Modules/Chat/` |
| IaC | Terraform (`deploy/infra`, `deploy/database`, `deploy/apps`, `deploy/edge` y `deploy/modules`). Crear la infraestructura y desplegar son pasos separados; eliminar lo desplegado y la infraestructura se hace con `terraform destroy` según los pasos documentados, sin un flujo automático ni una ejecución registrada. El pipeline no ejecuta `terraform apply`. | `deploy/README.md`, `.github/workflows/ci-deploy.yml` |
| SSL/TLS | HTTPS termina en el ingreso de Container Apps y HTTP responde 301 a HTTPS. El gateway envía `Strict-Transport-Security` (comprobado el 2-dic). Dev corre como `Development`; Redis va sin TLS en la red interna. | `src/Knock.Hosting/Security/`, `deploy/apps/variables.tf` |
| CDN de imágenes | **Requisito escrito no cumplido: no hay CDN desplegado.** El módulo de Front Door existe, pero la suscripción lo rechazó. | `docs/memoria/2026-11-21-KNOCK-296-cdn-no-desplegado.md` |
| Observabilidad | Application Insights, Log Analytics, una alerta métrica de peticiones fallidas, OpenTelemetry y registros con Serilog con redacción de datos sensibles. El plan tiene un tope diario de ingesta: al alcanzarlo deja de registrar. No se ha comprobado que la alerta se dispare. | `deploy/modules/shared/`, `src/Knock.Hosting/` |
| IA en el producto | Asistente sobre Azure OpenAI y sugerencia de oficio a partir de una foto sobre Azure AI Vision, con respaldo por plantillas o palabras. El 1-dic ambos respondieron desde un teléfono contra dev. No es un agente autónomo y **no se entrena un modelo propio** (ningún proyecto referencia ML.NET). | `deploy/apps/main.tf`, `src/Knock.Market.Api/` |
| Moderación | Content Safety en Market, Mensajería e Identity de dev; el nombre de la cuenta se compara solo con la lista local. **No se ha probado en vivo** que una foto indebida se rechace. | `src/Knock.Market.Api/Modules/Moderation/`, `specs/031` |

## Datos y caché

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Bases de datos | Azure DocumentDB (API de MongoDB) y Redis; ambas NoSQL. DocumentDB tiene acceso de red público, registrado como excepción. | `db/`, `deploy/database/`, `security/exceptions.yaml` |
| Redis y JWT | No se guarda el JWT. Redis guarda las sesiones canceladas (`sid`) para que se rechacen. | `src/Knock.Gateway/Hosting/RevokedSessions.cs` |
| Logout | `POST /api/v1/auth/logout` cancela la sesión. | `src/Knock.Identity.Api/Modules/Sesiones/` |
| Caché | Memoria del servicio, Redis y encabezados de caché en las respuestas que lo permiten; las privadas usan `no-store`. | `src/`, `docs/endpoints.md` |
| Rate limit | Límites de peticiones en el gateway y en los servicios, con contador en Redis. Medido el 4-dic: con límite de 10 por minuto en `/auth` pasaban 19 de 45 porque el proxy de entrada no era de confianza; al declarar su red en el gateway pasan exactamente 10, también con un `X-Forwarded-For` falso. El arreglo permanente, incluidos los servicios, está en el PR #546 (spec 035, enmienda pendiente de firma); mientras no se despliegue, los límites por IP de los servicios se comparten entre clientes. | `docs/rate-limit-matrix.md`, `src/Knock.Hosting/RateLimiting/`, `src/Knock.Hosting/ForwardedHeaders/` |
| Paginación | Por cursor (`cursor` y `nextCursor`); algunas listas acotadas no se paginan y lo justifica su spec. | `docs/openapi.publico.v1.json`, `docs/endpoints.md` |
| Índices y optimización | Simples, compuestos, únicos, parciales, TTL y geoespaciales (`2dsphere`). No se midieron planes de consulta de forma general. | `db/` |
| Serializador JSON | `System.Text.Json`. | `src/` |
| Compresión | Compresión JSON en Identity, Market y Mensajería; excluye `/api/v1/auth`, el panel en Identity, y el hub y las rutas internas en Mensajería. **El gateway no comprime.** | `src/Knock.Hosting/Http/JsonCompressionMiddleware.cs` |
| Middleware | Correlación, encabezados de seguridad, CORS, límite de cuerpo, redacción de registros, límites de peticiones y validación del token. | `src/Knock.Hosting/`, `src/*/Hosting/` |
| Versionamiento | La API se versiona por ruta (`/api/v1`) y cada PR declara su etiqueta de puntos. **El backend todavía no tiene etiquetas de Git ni un registro completo de versiones `X.Y.Z`**: las imágenes se etiquetan con el SHA. | `specs/012`, `docs/VERSIONES_DESPLEGADAS.md` |
| Tiempo real | Chat con SignalR. | `src/Knock.Messaging.Api/Modules/Chat/` |

## Seguridad y flujo de trabajo

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Herramientas en CI | Gitleaks, Semgrep, Checkov, Trivy, Dockle, ZAP baseline, OSV-Scanner, auditoría de paquetes NuGet, revisión de dependencias, oasdiff, jscpd, actionlint, SBOM CycloneDX y Stryker (informativo). El trabajo que resume el CI es `gate`. El 3-dic por la noche los rulesets `proteger-main` y `proteger-integracion` se desactivaron temporalmente por decisión del Tech Lead para integrar el cierre: comprobar con `gh api repos/Tensei-Devs/knock-backend/rulesets`. | `.github/workflows/` |
| Herramientas en CD | Al pasar el CI de `main`: acceso OIDC sin secretos guardados, detección de lo que cambió frente a la imagen viva, Trivy, Dockle, imágenes etiquetadas con el SHA, firma sin llave, atestación de SBOM, verificación de la firma antes de desplegar, actualización de Container Apps y pruebas de humo, con reversión manual. La primera firma real fue la corrida 47034689872 y cubrió solo la imagen de Mercado. | `.github/workflows/ci-deploy.yml` |
| CodeQL | **No se usa.** La configuración por omisión de GitHub no está activada y los análisis de code scanning revisados (los 100 más recientes) son todos de Semgrep. Fue una decisión del equipo (KNOCK-64). `codeql-action` aparece en el CI solo para subir el resultado de Semgrep. | `docs/QA_DEVSECOPS.md` §3.1, `.github/workflows/ci-pr.yml` |
| SonarCloud | Analiza `main`. Análisis de `33a3e4c1` (4-dic; API pública): Quality Gate **superado**, seguridad **A**, mantenibilidad **A**, fiabilidad **C** por un bug (`await foreach` sin token de cancelación, corregido en el PR de cierre), cobertura **89.9 %**, duplicación **0.8 %**, hotspots 100 % revisados. | `.github/workflows/sonarcloud.yml` |
| Ajustes de GitHub | Secret scanning, push protection y actualizaciones de seguridad de Dependabot activos. El 4-dic: 0 alertas de Dependabot, 0 de secretos y 1 de code scanning (un guion de desarrollo). | Ajustes del repositorio, `.github/dependabot.yml` |
| Porcentaje de seguridad | No existe una norma que dé un porcentaje. Nuestra matriz de 52 controles tomados de OWASP ASVS y MASVS (backend y móvil juntos) da **76 % comprobado** (39.5 de 52) el 2-dic por la noche; era 62 % el 27-nov. Parte de lo que falta depende de activar y probar controles ya construidos y no lo contamos. **Estimación sobre una lista corta del backend:** 18 de 21 controles (cerca del 86 %) mientras `main` esté sin protección. | Fila siguiente |
| Controles de la estimación | **Presentes (18):** SAST, DAST pasivo, escaneo de secretos en CI, Key Vault, análisis de dependencias, escaneo de contenedores, escaneo de IaC, validación de entradas, JWT con revocación, autorización por recurso, límite de peticiones, TLS, encabezados, redacción de registros, secret scanning, push protection, actualizaciones de seguridad y firma de imágenes (primera corrida, solo Mercado). **Faltan (3):** DAST activo, WAF y la protección de `main` (rulesets desactivados temporalmente el 3-dic; al reactivarlos vuelve a contar). | `.github/`, `src/`, `deploy/` |
| DAST | ZAP baseline **pasivo** contra la pila local del CI, en dos pasadas: 3 URL sin sesión y 86 con rutas con y sin sesión de prueba; 0 fallos y 0 avisos, con 1 regla ignorada por una excepción registrada (corrida 46915819312). No hay escaneo activo, ni contra la nube, ni prueba de penetración. | `security/exceptions.yaml`, `security/zap-rules.tsv` |
| OWASP | Hay modelo de amenazas, una tabla de OWASP API Security Top 10 con control y prueba, y una prueba de arquitectura que exige que cada ruta declare su autorización. No equivale a una auditoría externa. | `docs/modelo-de-amenazas.md`, `docs/QA_DEVSECOPS.md` §4 |
| ¿Nivel bancario o fintech? | **No.** No hay prueba de penetración, WAF, DAST activo, copias de seguridad automáticas ni restauración probada sobre un respaldo del entorno (solo con datos sintéticos), y la base de datos tiene acceso de red público. | `docs/modelo-de-amenazas.md` |
| ¿Vulnerabilidades críticas? | No conocemos ninguna. SonarCloud reporta 0 vulnerabilidades en `main` y el CI de `d5a34680` pasó los análisis de secretos, SAST, dependencias y contenedores. Esto no equivale a un pentest. | CI, `security/exceptions.yaml` |
| MCP | Atlassian (Jira). El producto no expone MCP. | `.mcp.json`, `docs/mcp.md` |
| Agentes de IA (desarrollo) | 7 definiciones en `.agents/agents` (replicadas en `.claude` y `.github`) y 11 en `.opencode/agents`. | `.agents/`, `.opencode/` |
| Skills | 17 en `.agents/skills` y 25 en `.opencode/skills`. | `.agents/`, `.opencode/` |
| Memoria del proyecto | `Memoria.md` y una entrada por tarea en `docs/memoria/`. | `Memoria.md`, `docs/memoria/` |
| Specs | 98 archivos `spec.md` contados el 2-dic: 67 numeradas, 5 de defectos (`BUG-*`) y 26 históricas en `_legacy`. Ver «Trazabilidad». | `specs/` |

## Endpoints

Contados en los tres contratos OpenAPI por servicio (`docs/openapi.v1.json` para Market, `openapi.identity.v1.json` y `openapi.messaging.v1.json`) y en el contrato público.

| Dato | Contratos de `d5a34680` | `4069be4b` (2-dic) |
|---|---|---|
| Operaciones en los contratos | 182 | 181 |
| De negocio | 154 (132 de la app o públicas y 22 del panel) | 154 |
| Internas entre servicios | 26 | 25 |
| `/health` | 2 | 2 |
| Contrato público que consume la app | 153 | 153 |

Fuera de esa cuenta: `/health` del gateway, `/health/ready` y el hub `/hubs/chat`. Que una ruta exista no significa que su función esté habilitada. Inventario endpoint → spec → pruebas: `docs/evaluacion/generado/endpoints.md`.

**¿Endpoints sin spec?** De negocio, ninguno. 5 rutas internas no aparecen citadas en ningún `spec.md`: `interno/opiniones-moderadas`, `interno/reportes-no-terminados`, `interno/tecnicos-eliminados`, `interno/tecnicos/{usuarioId}/eliminado` e `interno/visitas/{visitaId}/reporte-no-terminado`. La comprobación es una búsqueda de la ruta en el texto.

## Trazabilidad

`python scripts/sdd_lint.py --trace <ID>` sobre `4069be4b`, spec por spec (2-dic). Comprueba que exista una prueba que cite el criterio por su nombre: **no** comprueba que esa prueba pase ni que cubra todo el criterio.

| Grupo | Specs | Criterios o casos | Con prueba | Se verifican con un comando | Sin verificación |
|---|---|---|---|---|---|
| Numeradas | 67 | 1336 | 1282 | 43 | 11 |

Sin verificación: 004 CA-02; 005 CA-01 y CA-02; 008 CA-03; 014 CA-03; 020 CA-E01 a CA-E05, y 052 CA-23. Varios tienen una enmienda de trazabilidad firmada que ya está fusionada en `sprint-05` (#527; las cifras de esta tabla son anteriores); el 004 CA-02 (revisión obligatoria en las ramas) **no se cumple** hasta configurar las reglas. Las specs de defectos e históricas no se volvieron a medir.

## Pruebas

Cifras ejecutadas en el CI de `main` sobre `d5a34680` (corrida `ci-pr` 47306418895, 4-dic), sin fallos ni pruebas omitidas.

| Tipo | Pruebas ejecutadas | Proyecto |
|---|---|---|
| Unitarias | 3733 | `tests/UnitTest` |
| Rendimiento (categoría `Performance`) | 48 | `tests/UnitTest` |
| Integración | 1517 | `tests/IntegrationTest` |
| Seguridad | 702 | `tests/SecurityTest` |
| Base de datos | 295 | `tests/DatabaseTest` |
| Arquitectura | 86 | `tests/ArchitectureTest` |
| Contrato | 56 | `tests/ContractTest` |
| **Total** | **6437** | |

El recuento estático de `generado/cifras.md` cuenta métodos, no casos ejecutados, y por eso no coincide.

Cobertura combinada del CI: **65.3 % de líneas y 55.5 % de ramas** (mínimos: 60 % y 50 %). SonarCloud mide aparte (89.9 % en `main`) con otro alcance y no se comparan.

**Mutación (Stryker):** informativa, no bloquea; no hay una puntuación del proyecto completo (sin medir). Además existen pruebas de humo en `tests/smoke/` y guiones k6 en `tests/perf/`, que el CI no ejecuta; no hay resultados de carga contra la nube (sin medir).

## Decisiones, alcance, riesgos y pendientes

### Decisiones de arquitectura

- Inteligencia artificial con servicios de la nube: la sugerencia de oficio usa Azure AI Vision y el asistente usa Azure OpenAI. El requisito escrito (punto 19) permite usar las funciones de la nube elegida y pide crear las propias solo si la nube no las ofrece; por eso no entrenamos un modelo propio.
- Redis dentro del entorno de contenedores, sin TLS interno: no tiene ingreso externo, exige contraseña guardada en Key Vault y no persiste datos. El tráfico entre los servicios y Redis viaja sin cifrar dentro del entorno.
- Base de datos con acceso de red público filtrado: el plan gratuito no incluye red privada. Toda conexión exige credenciales y TLS, cada servicio tiene su propia cadena en Key Vault con permisos por secreto y el cortafuegos del clúster solo admite los servicios de Azure y las direcciones de administración.
- Firma de tokens con llave compartida (HS256): la llave vive en Key Vault y el panel usa una llave distinta de la de la aplicación. No usamos llaves asimétricas.

### Alcance de la evaluación

- Requisito escrito que no cumplimos: publicar las imágenes en la CDN de la nube (punto 15). La suscripción de estudiante y el costo cero no incluyen CDN; las imágenes se sirven desde el almacenamiento de Azure con caché larga.
- Controles de nuestra matriz que no encontramos en los requisitos escritos ni en las preguntas de evaluación: cortafuegos de aplicaciones web y prueba de penetración independiente. Siguen como no cumplidos en la matriz. Sí hacemos análisis estático, de dependencias, de secretos y de contenedores, un escaneo dinámico básico, límites de peticiones y validación de entradas, que no equivalen a una prueba de penetración.
- Textos legales: son parte del alcance académico, están publicados y no tienen revisión de un profesional del derecho.

### Riesgos residuales

- Un componente comprometido dentro del entorno de contenedores podría observar el tráfico a Redis.
- La base depende de las credenciales y de las reglas del cortafuegos: una credencial filtrada podría usarse desde una dirección permitida.
- Quien obtenga la llave compartida podría firmar tokens; la mitigación es su custodia y rotación.
- Si Redis se reinicia, una sesión cerrada puede seguir válida hasta 15 minutos.
- Sin cortafuegos de aplicaciones ni prueba de penetración puede haber fallos que los análisis automáticos no detecten.

### Pendientes de validación y cierre (temporales)

- Repetir en teléfono el recorrido de 28 pasos con el backend desplegado, y la suite de integración.
- Activar y validar App Check y los demás controles del teléfono.
- Publicar los textos legales y de la app actualizados, el rediseño del panel y el paquete definitivo de la aplicación.
- Activar los rulesets de protección de las ramas.
- Copias de seguridad automáticas y restauración probada sobre un respaldo del entorno.
- El paso de eliminación del despliegue como ejecución registrada y la tabla de versionamiento por escrito.
- Publicación en producción en Google Play (solicitud enviada).

## Avance del proyecto

| Dato | Cifra | Cómo se comprobó |
|---|---|---|
| PR fusionados desde el 10-nov | 462 (331 hacia `sprint-05`, 75 a `sprint-04`, 30 a `develop`, 13 a `release`, 10 a `main`, 3 a otras ramas) | `gh pr list --state merged`, 2-dic (noche) |
| PR fusionados desde el inicio (4-nov) | 504 | Misma consulta |
| Specs | 98 archivos `spec.md` (67 numeradas, 5 `BUG-*`, 26 históricas) | `specs/` |
| Jira, Sprint 5 | 70 tarjetas, todas terminadas al 1-dic | Registro de planeación del equipo |
