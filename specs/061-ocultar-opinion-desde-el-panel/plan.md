# Plan 061 — Ocultar una opinión desde el panel (KNOCK-133)

> Parte de `spec.md` (estado Aprobada). Redactado el 2026-11-29 a partir de la spec y de lo que ya hace el código de `sprint-05`; no agrega requisitos.

## Enfoque
1. **Regla y validador.** El motivo de 8 a 300 caracteres y la idempotencia de ocultar y mostrar (`ReviewRules` y el validador del cuerpo), con unitarias.
2. **Un solo cambio atómico en Mercado.** `ReviewStore.SetHiddenAsync` pone o quita `oculta`, `ocultaPor`, `ocultaEn` y `ocultaMotivo`, recalcula la reputación del técnico con las opiniones no ocultas, sube la generación de caché de lectura del técnico (spec 051 R-16) y escribe `OpinionModerada` en la bandeja de salida, todo en la misma transacción, con relectura y `KeyedGate` por opinión para que dos ocultamientos simultáneos dejen un solo evento. Nada se borra (R-07).
3. **Rutas del panel.** `AdminReviewsController` (`ocultar` y `mostrar`) con el esquema `PanelBearer`, permiso `reviews:moderate` y política `admin-opiniones`. La puerta de permisos de Mercado deja de ser `DenyAll`: `IdentityPanelPermissionGate` consulta a Identidad por una ruta interna y falla cerrado; el doble factor no es un claim porque Identidad solo emite el token del panel tras el TOTP.
4. **Entrega del evento.** `EntregaOpinionModerada` (bandeja de Mercado) llama a Identidad (permiso `opinion-moderada`) y al aviso del técnico en Mensajería; en Identidad `OpinionModeradaConsumer` escribe `opinion_ocultada` u `opinion_mostrada` en `panel_auditoria`, idempotente por `eventoId` y sin texto.
5. **Aviso al técnico (R-07a).** Tipo `opinion_oculta` de texto fijo en el catálogo de la spec 037 (rol `tecnico`, categoría `sistema`), solo al ocultar; mostrar no avisa y el autor no recibe aviso.
6. **Gateway y contrato.** Ruta del panel dentro de `/api/v1/admin/**`; OpenAPI de Mercado regenerado y documentación.

## Archivos que se crean o cambian
- Mercado, módulo `Reviews`: `Controllers/V1/AdminReviewsController.cs`, `Services/ReviewModerationService.cs`, `Data/ReviewStore.cs`, `Domain/ReviewRules.cs`, `ReviewsModuleExtensions.cs`.
- Mercado, `Hosting/` y `Common/Bandeja/`: `IdentityPanelPermissionGate.cs`, `MarketRateLimits.cs` (política `admin-opiniones`), `ModulesExtensions.cs`, `EntregaOpinionModerada.cs`, `EntregaServicio.cs`.
- Identidad, módulo `Panel`: `Controllers/V1/InternalOpinionModeratedController.cs`, `Controllers/V1/InternalPanelPermissionController.cs`, `Services/OpinionModeradaConsumer.cs`, `Data/PanelData.cs`, `PanelModuleExtensions.cs`.
- Mensajería, módulo `Avisos`: `Domain/AvisoRules.cs` (tipo `opinion_oculta`).
- `src/Knock.Gateway/appsettings.json` (ruta `panel-admin-opiniones`).
- `tests/UnitTest/Reviews/Spec061OcultarOpinionTests.cs` y `Spec061PuertaRealTests.cs`, `tests/IntegrationTest/Reviews/Spec061OcultarOpinionTests.cs` y `Spec061PuertaRealHttpTests.cs`, `tests/IntegrationTest/Identity/Spec061AuditoriaOpinionTests.cs`, `tests/SecurityTest/Messaging/Spec061AvisoTecnicoTests.cs` y los casos de `Spec033GatewayTests`.
- `docs/openapi.v1.json` (Mercado), `docs/openapi.identity.v1.json`, `docs/endpoints.md`, `docs/rate-limit-matrix.md`, `docs/events.md` y una entrada en `docs/memoria/`.

## Dependencias
- Specs 051 (reputación, caché y campo `oculta`), 053 (panel y `reviews:moderate`), 045 (`PanelBearer` en Mercado), 054 (bandeja de salida), 033 (doble factor), 037 (catálogo de avisos) y 056 (credencial de servicio de las rutas internas).
- Sin dependencias nuevas.

## Orden y paralelismo
1. Validador y reglas (T-01), luego el almacén transaccional (T-02).
2. Controlador y límite (T-03) y evento con su entrega (T-04); después el consumidor de Identidad (T-05) y el aviso al técnico (T-05a), que se pueden hacer a la vez.
3. Gateway (T-06) y seguridad negativa con la puerta real de permisos (T-07).
4. Contrato y documentación (T-08) y los gates (T-09) al final.

## Verificación
- `python scripts/sdd_lint.py --trace 061` sin faltantes (CA-01 a CA-10, incluido CA-09a); gates de `AGENTS.md §5`; `docs/memoria/` al día.
- Par revisor y `security-reviewer` (hay autenticación del panel): los hace una persona.
