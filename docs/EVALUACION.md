# Evaluación del backend: respuestas verificadas

Fecha: 2026-12-02 (noche). La rama `main` está en `8b363eb4` (#534) y está desplegada en el ambiente dev de Azure (`ci-deploy` 47034689872). Specs, endpoints, trazabilidad y conteo de pruebas se midieron sobre `4069be4b` (#526) y su CI; no se volvieron a medir. Cada respuesta indica dónde se comprueba y dice también lo que **no** hay. Lo que no se pudo medir dice «sin medir». Lo que todavía no se comprueba va marcado como `[PENDIENTE main: …]`.

Comprobado en vivo el 2-dic por la noche, sin sesión: `/health`, `/health/ready` y `/api/v1/oficios` responden 200 por el gateway y `/api/v1/me`, 401.

## Despliegue y comprobaciones del 2 de diciembre

| Qué | Estado |
|---|---|
| Despliegue de `main` | `8b363eb4` con `ci-deploy` 47034689872 en verde. Solo cambió Mercado (imagen `8b363eb4`); gateway, Identidad y Mensajería siguen en `dc6f0b23`, sin cambios de código. Los cuatro servicios quedaron listos. El CI del push a `main` pasó al segundo intento (falso positivo intermitente de la regla 10062 de ZAP; arreglo definitivo por decidir) |
| Borrado de usuarios en Firebase Authentication por identificador exacto | Terraform aplicado (1 recurso agregado, 1 modificado, ninguno destruido) y reflejado en `dev.tfvars` |
| Firma de imágenes sin llave (cosign), SBOM atestada y verificación antes de desplegar | Primera corrida real en verde (47034689872), **solo para Mercado**, la única imagen reconstruida |
| Reparto de solicitudes con técnico sin calificación | Corregido (#530) y desplegado |
| Recorrido de 28 pasos en teléfono (tarde, antes de la corrección) | 15 correctos, 6 con fallo y 8 omitidos; eliminación de cuenta y dejar de ser técnico correctos. Causas: reparto (corregido), guion de prueba (corregido), faltaban sinónimos de búsqueda en dev (cargados) y un fallo de la edición del perfil sin causa determinada. `[PENDIENTE main: recorrido en teléfono]` |
| Retención | Los 9 mecanismos de borrado automático comprobados en dev con los valores esperados; Application Insights a 30 días (su Terraform, #533, está en `sprint-05`). **No hay copias de seguridad automáticas** |
| App Check | El gateway ya registra «ausente» en observación; falta la prueba con teléfono. `[PENDIENTE main: CA-09 App Check]` `[PENDIENTE main: App Check activo]` |
| Panel desplegado | Acceso con SMS y TOTP y rol administrador comprobado; no cada acción contra el servidor |
| Scripts de `db/` | Se aplican a mano: el pipeline no los ejecuta. Los índices de retención se comprobaron el 2-dic; falta confirmar los scripts 057 a 059 |

## Infraestructura y despliegue

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Nube | Microsoft Azure: Container Apps, DocumentDB (API de MongoDB), Redis, Blob Storage, Key Vault, Container Registry, Application Insights y tres cuentas de IA creadas con Terraform el 30-nov: Content Safety, AI Vision (F0) y Azure OpenAI (S0, implementación `asistente` con `gpt-5.1`). | `deploy/` |
| ¿Está desplegado? | Sí, en el ambiente dev: Mercado con `8b363eb4`; gateway, Identity y Messaging con `dc6f0b23`, sin cambios de código entre ambos. | `.github/workflows/ci-deploy.yml`, `docs/VERSIONES_DESPLEGADAS.md` |
| Servicios externos fuera de Azure | Firebase Authentication (acceso por celular), Firebase Cloud Messaging (avisos push) y Firebase App Check (modo de observación) de Google; Google Play para la distribución; GitHub para el repositorio y el CI, Jira para la gestión y SonarCloud para el análisis. | `src/`, `deploy/apps/main.tf` |
| Arquitectura | Microservicios: tres servicios (Identity, Messaging y Market) detrás de un API Gateway con YARP; cada servicio tiene su propia base de datos. | `src/`, `specs/001` |
| Instancias | Dev: máximo 1 réplica por aplicación; Redis fija en 1. El perfil de evaluación define 2 réplicas por servicio y **no está aplicado**. | `deploy/apps/envs/`, `deploy/apps/main.tf` |
| Load balancer | El ingreso integrado de Container Apps reparte entre réplicas; no hay un balanceador aparte y con una sola réplica no hay reparto. | `deploy/modules/service/` |
| IaC | Terraform (`deploy/infra`, `deploy/database`, `deploy/apps`, `deploy/edge` y `deploy/modules`). Crear la infraestructura y desplegar son pasos separados; eliminar lo desplegado y la infraestructura se hace con `terraform destroy` según los pasos documentados, sin un flujo automático ni una ejecución registrada. El pipeline no ejecuta `terraform apply`. | `deploy/README.md`, `.github/workflows/ci-deploy.yml` |
| SSL/TLS | HTTPS termina en el ingreso de Container Apps y HTTP responde 301 a HTTPS. El gateway envía `Strict-Transport-Security` (comprobado el 2-dic). Dev corre como `Development`; Redis va sin TLS en la red interna. | `src/Knock.Hosting/Security/`, `deploy/apps/variables.tf` |
| CDN de imágenes | **Requisito escrito no cumplido: no hay CDN desplegado.** El módulo de Front Door existe, pero la suscripción lo rechazó. | `docs/memoria/2026-11-21-KNOCK-296-cdn-no-desplegado.md` |
| Observabilidad | Application Insights, Log Analytics, una alerta métrica de peticiones fallidas, OpenTelemetry y registros con Serilog con redacción de datos sensibles. No se ha comprobado que la alerta se dispare. | `deploy/modules/shared/`, `src/Knock.Hosting/` |
| IA en el producto | Asistente sobre Azure OpenAI y sugerencia de oficio a partir de una foto sobre Azure AI Vision, con respaldo por plantillas o palabras. El 1-dic ambos respondieron desde un teléfono contra dev. No es un agente autónomo y **no se entrena un modelo propio** (ningún proyecto referencia ML.NET). | `deploy/apps/main.tf`, `src/Knock.Market.Api/` |
| Moderación | Content Safety habilitado en Market y Mensajería de dev, incluida la moderación del chat. **No se ha probado en vivo** que una foto indebida se rechace. | `src/Knock.Market.Api/Modules/Moderation/`, `src/Knock.Messaging.Api/` |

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
| Versionamiento | La API se versiona por ruta (`/api/v1`) y cada PR declara su etiqueta de puntos. **El backend todavía no tiene etiquetas de Git ni un registro completo de versiones `X.Y.Z`**: las imágenes se etiquetan con el SHA. | `specs/012`, `docs/VERSIONES_DESPLEGADAS.md` |
| Tiempo real | Chat con SignalR. | `src/Knock.Messaging.Api/Modules/Chat/` |

## Seguridad y flujo de trabajo

| Pregunta | Respuesta | Dónde se comprueba |
|---|---|---|
| Herramientas en CI | Gitleaks, Semgrep, Checkov, Trivy, Dockle, ZAP baseline, OSV-Scanner, auditoría de paquetes NuGet, revisión de dependencias, oasdiff, jscpd, actionlint, SBOM CycloneDX y Stryker (informativo). El único check requerido en `main` es `gate`; `sprint-05`, `develop` y `release` **no tienen reglas**. | `.github/workflows/` |
| Herramientas en CD | Al pasar el CI de `main`: acceso OIDC sin secretos guardados, detección de lo que cambió frente a la imagen viva, Trivy, Dockle, imágenes etiquetadas con el SHA, firma sin llave, atestación de SBOM, verificación de la firma antes de desplegar, actualización de Container Apps y pruebas de humo, con reversión manual. La primera firma real fue la corrida 47034689872 y cubrió solo la imagen de Mercado. | `.github/workflows/ci-deploy.yml` |
| CodeQL | **No se usa.** La configuración por omisión de GitHub no está activada y los análisis de code scanning revisados (los 100 más recientes) son todos de Semgrep. Fue una decisión del equipo (KNOCK-64). `codeql-action` aparece en el CI solo para subir el resultado de Semgrep. | `docs/QA_DEVSECOPS.md` §3.1, `.github/workflows/ci-pr.yml` |
| SonarCloud | Analiza `main`. Análisis de `8b363eb4` (2-dic; API pública): seguridad **A**, fiabilidad **A**, mantenibilidad **A**, cobertura **89.9 %** (no llega a 90 % por una décima), duplicación **0.8 %**, 4 hallazgos, hotspots 100 % revisados y Quality Gate **superado**. | `.github/workflows/sonarcloud.yml` |
| Ajustes de GitHub | Secret scanning, push protection, actualizaciones de seguridad de Dependabot y reporte privado de vulnerabilidades activos (consultado el 30-nov). El 2-dic no hay alertas de Dependabot abiertas y hay 1 de code scanning. | Ajustes del repositorio, `.github/dependabot.yml` |
| Porcentaje de seguridad | No existe una norma que dé un porcentaje. Nuestra matriz de 52 controles tomados de OWASP ASVS y MASVS (backend y móvil juntos) da **76 % comprobado** (39.5 de 52) el 2-dic por la noche; era 62 % el 27-nov. Parte de lo que falta depende de activar y probar controles ya construidos y no lo contamos. **Estimación sobre una lista corta del backend:** 19 de 21 controles (cerca del 90 %). | Fila siguiente |
| Controles de la estimación | **Presentes (19):** SAST, DAST pasivo, escaneo de secretos en CI, Key Vault, análisis de dependencias, escaneo de contenedores, escaneo de IaC, validación de entradas, JWT con revocación, autorización por recurso, límite de peticiones, TLS, encabezados, redacción de registros, `main` protegida, secret scanning, push protection, actualizaciones de seguridad y firma de imágenes (primera corrida, solo Mercado). **Faltan (2):** DAST activo y WAF. | `.github/`, `src/`, `deploy/` |
| DAST | ZAP baseline **pasivo** contra la pila local del CI, en dos pasadas: 3 URL sin sesión y 86 con rutas con y sin sesión de prueba; 0 fallos y 0 avisos, con 1 regla ignorada por una excepción registrada (corrida 46915819312). No hay escaneo activo, ni contra la nube, ni prueba de penetración. | `security/exceptions.yaml`, `security/zap-rules.tsv` |
| OWASP | Hay modelo de amenazas, una tabla de OWASP API Security Top 10 con control y prueba, y una prueba de arquitectura que exige que cada ruta declare su autorización. No equivale a una auditoría externa. | `docs/modelo-de-amenazas.md`, `docs/QA_DEVSECOPS.md` §4 |
| ¿Nivel bancario o fintech? | **No.** No hay prueba de penetración, WAF, DAST activo, copias de seguridad automáticas ni restauración probada sobre un respaldo del entorno (solo con datos sintéticos), y la base de datos tiene acceso de red público. | `docs/modelo-de-amenazas.md` |
| ¿Vulnerabilidades críticas? | No conocemos ninguna. Corrida 46915819312: Semgrep 0 hallazgos (155 reglas, 3012 archivos). Hay 1 alerta de code scanning abierta y SonarCloud reporta en `main` las vulnerabilidades de su fila. Esto no equivale a un pentest. | CI, `security/exceptions.yaml` |
| MCP | Atlassian (Jira). El producto no expone MCP. | `.mcp.json`, `docs/mcp.md` |
| Agentes de IA (desarrollo) | 7 definiciones en `.agents/agents` (replicadas en `.claude` y `.github`) y 11 en `.opencode/agents`. | `.agents/`, `.opencode/` |
| Skills | 17 en `.agents/skills` y 25 en `.opencode/skills`. | `.agents/`, `.opencode/` |
| Memoria del proyecto | `Memoria.md` y una entrada por tarea en `docs/memoria/`. | `Memoria.md`, `docs/memoria/` |
| Specs | 98 archivos `spec.md`: 67 numeradas, 5 de defectos (`BUG-*`) y 26 históricas en `_legacy` (2 de ellas reemplazadas). Ver «Trazabilidad». | `specs/` |

## Endpoints

Contados en los tres contratos OpenAPI por servicio (`docs/openapi.v1.json` para Market, `openapi.identity.v1.json` y `openapi.messaging.v1.json`) y en el contrato público.

| Dato | Contratos de `4069be4b`, sin cambios hasta `8b363eb4` (desplegado) | `05e266af` (despliegue anterior) |
|---|---|---|
| Operaciones en los contratos | 181 | 170 |
| De negocio | 154 (Market 82, Identity 57, Messaging 15) | 148 (Market 80, Identity 53, Messaging 15) |
| Internas entre servicios | 25 | 20 |
| `/health` | 2 | 2 |
| Contrato público que consume la app | 153 | 147 |

Fuera de esa cuenta: `/health` del gateway, `/health/ready` y el hub `/hubs/chat`. Que una ruta exista no significa que su función esté habilitada.

**¿Endpoints sin spec?** Ninguno: las 154 rutas de negocio de `4069be4b` aparecen citadas en algún `spec.md`. La comprobación es una búsqueda por texto de la ruta (sin distinguir el método HTTP): no demuestra que cada spec sea anterior a su endpoint.

## Trazabilidad

`python scripts/sdd_lint.py --trace <ID>` sobre `4069be4b`, spec por spec (2-dic). Comprueba que exista una prueba que cite el criterio por su nombre: **no** comprueba que esa prueba pase ni que cubra todo el criterio.

| Grupo | Specs | Criterios o casos | Con prueba | Se verifican con un comando | Sin verificación |
|---|---|---|---|---|---|
| Numeradas | 67 | 1336 | 1282 | 43 | 11 |

Sin verificación: 004 CA-02; 005 CA-01 y CA-02; 008 CA-03; 014 CA-03; 020 CA-E01 a CA-E05, y 052 CA-23. Varios tienen una enmienda de trazabilidad firmada que ya está fusionada en `sprint-05` (#527; las cifras de esta tabla son anteriores); el 004 CA-02 (revisión obligatoria en las ramas) **no se cumple** hasta configurar las reglas. Las specs de defectos e históricas no se volvieron a medir.

## Pruebas

Cifras ejecutadas en el CI sobre `develop` en `41385374` (corrida `ci-pr` 46915819312, en verde, mutación incluida). Después entraron #525, #526 y #530; el CI de `main` en `8b363eb4` terminó en verde al segundo intento y no repetimos aquí su conteo.

| Tipo | Pruebas ejecutadas | Proyecto |
|---|---|---|
| Unitarias | 3712 | `tests/UnitTest` |
| Rendimiento (categoría `Performance`) | 48 | `tests/UnitTest` |
| Integración | 1508 | `tests/IntegrationTest` |
| Seguridad | 694 | `tests/SecurityTest` |
| Base de datos | 295 | `tests/DatabaseTest` |
| Arquitectura | 83 | `tests/ArchitectureTest` |
| Contrato | 56 | `tests/ContractTest` |
| **Total** | **6396** | |

Métodos declarados en el código de `4069be4b` (un `Theory` ejecuta varios casos, por eso no coinciden): unitarias 1827, integración 1131, seguridad 312, base de datos 202, arquitectura 52 y contrato 32.

Cobertura combinada del CI: **76.6 % de líneas y 66.9 % de ramas** (mínimos: 60 % y 50 %). SonarCloud mide aparte (89.9 % en `main`) y no se comparan.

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
- Reglas de protección obligatoria de las ramas.
- Copias de seguridad automáticas y restauración probada sobre un respaldo del entorno.
- Dos instancias por servicio, el paso de eliminación del despliegue como ejecución registrada y la tabla de versionamiento por escrito.
- Publicación en producción en Google Play (solicitud enviada).

## Avance del proyecto

| Dato | Cifra | Cómo se comprobó |
|---|---|---|
| PR fusionados desde el 10-nov | 462 (331 hacia `sprint-05`, 75 a `sprint-04`, 30 a `develop`, 13 a `release`, 10 a `main`, 3 a otras ramas) | `gh pr list --state merged`, 2-dic (noche) |
| PR fusionados desde el inicio (4-nov) | 504 | Misma consulta |
| Specs | 98 archivos `spec.md` (67 numeradas, 5 `BUG-*`, 26 históricas) | `specs/` |
| Jira, Sprint 5 | 70 tarjetas, todas terminadas al 1-dic | Registro de planeación del equipo |
