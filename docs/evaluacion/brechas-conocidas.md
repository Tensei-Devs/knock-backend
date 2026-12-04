# Brechas conocidas del backend

Lista de lo que **no** está o **no actúa** hoy, para que nadie (persona o IA) lo infiera de las specs como si existiera. **Una spec aprobada no es un control implementado.** Revisada el 2026-12-03. La lista anterior, del 2026-11-21, quedó superada y se consulta en el historial de Git.

## A. Controles que existen en el repositorio pero no actúan
| Brecha | Estado real | Cómo comprobarlo |
|---|---|---|
| App Check obligatorio | El gateway verifica en modo observación; la exigencia existe por configuración (`enforce_app_check`) y está apagada: siguen llegando peticiones legítimas sin token. | `deploy/apps/variables.tf`; Application Insights, evento `appcheck_observacion` |
| Revisión con IA (`ai-review`) | Apagada: la variable `AI_REVIEW` no existe. No es un control activo. | `gh variable list` |
| Reglas de rama y de commits (`branch-name` en CI) | El trabajo se omite: la variable `ENFORCE_BRANCH_RULES` no existe. | `gh variable list`; última corrida de `ci-pr` |
| Protección de `main` | Los rulesets `proteger-main` y `proteger-integracion` se **desactivaron temporalmente** el 3-dic por la noche, por decisión del Tech Lead, para integrar el cierre; deben reactivarse al terminar. Mientras sigan así, nada en GitHub obliga a pasar por PR ni a esperar `gate`. | `gh api repos/<repo>/rules/branches/main` |
| Mutación con Stryker | Informativa; no bloquea y no hay puntuación del proyecto completo. | `ci-pr`; KNOCK-282 |
| Dependabot (versiones) | PR de actualización de versión pausados (`open-pull-requests-limit: 0`) y rutas antiguas en la configuración. Las alertas y actualizaciones de seguridad son un ajuste aparte. | `.github/dependabot.yml` |

## B. Controles que faltan
- **Cortafuegos de aplicaciones (WAF), DAST activo y prueba de penetración:** no existen. El DAST del CI es ZAP baseline pasivo contra la pila local.
- **Aprobación humana antes de desplegar `main`:** `ci-deploy` despliega tras un `ci-pr` verde. Solo el redespliegue manual declara `environment: evaluacion`.
- **Copias de seguridad automáticas** de la base de datos y restauración probada sobre un respaldo del entorno.
- **Versionamiento por etiquetas:** no hay etiquetas de Git; las imágenes se etiquetan con el SHA (`docs/VERSIONES_DESPLEGADAS.md`).

## C. Funciones limitadas o no desplegadas
| Función | Estado |
|---|---|
| Aviso de ausencia del técnico (HU-041, criterio 1) | **Pendiente.** La spec 064 solo registra el hecho y avisa (D-01): no crea el reporte de gravedad media ni permite elegir otra cotización. |
| CDN de imágenes | **No desplegada.** La suscripción Azure for Students rechaza Front Door (error 400). El módulo está en `deploy/edge/`; detalle en `docs/memoria/2026-11-21-KNOCK-296-cdn-no-desplegado.md` y ADR-007. Las imágenes públicas salen del Blob con caché larga. Las fotos de verificación nunca pasan por una CDN. |
| Compresión en el gateway | No comprime; comprimen los servicios, con exclusiones (`src/Knock.Hosting/Http/JsonCompressionMiddleware.cs`). |
| Redis | Una sola réplica, sin TLS interno ni persistencia. |
| Chat con apps anteriores a `app-v1.3.0-n4` | Con 2 réplicas de Messaging y sin sesiones fijas, esas versiones fallan el chat en vivo (10 de 12 intentos, 4-dic). |
| Límite por IP en los servicios | Hasta desplegar el PR #546, el límite por IP de Identity, Messaging y Market se comparte entre clientes; la puerta de entrada lo tiene corregido por una variable agregada a mano en dev. |
| Visita bloqueada por un reporte | Sigue `confirmada` y cuenta como pendiente: el técnico no puede dejar de serlo hasta que se cancele (riesgo de la spec 022). |
| Base de datos | Acceso de red público filtrado por cortafuegos y credenciales. |
| Modelo propio de IA | No se entrena ninguno; ningún proyecto referencia ML.NET. La IA del producto usa servicios de Azure. |

## D. Evidencia que hay que verificar en vivo
- El número de réplicas desplegado se consulta con `az containerapp replica list`; los archivos `deploy/apps/envs/*.tfvars` no son el estado desplegado.
- El rechazo en vivo de una foto indebida por la moderación no está probado.
- Los planes de consulta (`explain()`) de la base desplegada no se midieron de forma general.
- Las cifras de `generado/cifras.md` son **estáticas**; el número de pruebas ejecutadas sale de la última corrida de `ci-pr`.
- La cobertura de endpoints por pruebas en `generado/endpoints.md` es una heurística por cita de la ruta; puede fallar si la ruta se arma por partes.

## E. Preguntas que no se responden con un número
Un porcentaje de «seguridad según DevSecOps» o una comparación con banca o fintech no tienen un criterio verificable en una norma. Se entrega la lista de controles (`docs/QA_DEVSECOPS.md`) y se dice que no es nivel bancario.
