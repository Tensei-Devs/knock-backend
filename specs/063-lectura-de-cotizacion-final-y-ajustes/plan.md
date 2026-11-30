# Plan 063 — Lectura de la cotización final y de los ajustes de precio pendientes (KNOCK-266)

> Parte de `spec.md` (estado Aprobada, con la enmienda del 2026-11-24). Redactado el 2026-11-29 a partir de la spec y de lo que ya hace el código de `sprint-05`; no agrega requisitos.

## Enfoque
Dos lecturas nuevas sobre lo que la spec 049 ya escribe (`visitas.cotizacionFinal` y `ajustes_precio`), sin colecciones, campos ni índices nuevos.
1. **Vigencia calculada al leer.** `FinalQuoteRules.EffectiveState` informa `vencida` para una cotización `enviada` cuyo `venceEn` ya pasó, e `IsAdjustmentLive` deja fuera el ajuste pendiente vencido, sin escribir nada (R-02, R-05). Se prueba primero, con unitarias.
2. **Lecturas del almacén.** `FinalQuoteStore.FindFinalQuoteAsync` y `ListPendingAdjustmentsAsync` filtran por el `_id` de la visita; el servicio (`FinalQuoteService.ReadFinalQuoteAsync` y `ReadPendingAdjustmentsAsync`) comprueba que la persona sea el cliente dueño o el técnico de la visita y devuelve la misma 404 para ajena, inexistente o sin cotización (R-01). Los ajustes salen a lo más uno por cotización y por `venceEn` ascendente, con `items` vacío si no hay (R-04).
3. **Acciones en `FinalQuoteController`.** `GET /api/v1/visitas/{id}/cotizacion-final` y `GET /api/v1/visitas/{id}/ajustes-pendientes` (el controlador de escritura de la spec 049) con `Cache-Control: private, no-store`, sin `ETag` y el límite general de lectura de visitas (R-07). Un `id` mal formado responde 400 `invalid_id` por la convención de la spec 002 (R-10), vía `MalformedId` de `BusinessRuleController`, según la enmienda del 2026-11-24 que sustituyó el 422.
4. **Gateway.** Las rutas de `visitas` se declaran una por una, así que se agregan `mercado-visita-cotizacion-final-lectura` y `mercado-visita-ajustes-pendientes` con la política `default` y el CORS `knock`.
5. **Contrato.** OpenAPI de Mercado regenerado con `scripts/export_openapi.py` (200, 400, 401, 404 y 429 con ProblemDetails) y `docs/endpoints.md`.

## Archivos que se crean o cambian
- Mercado, módulo `Requests`: `Controllers/V1/FinalQuoteController.cs`, `Controllers/BusinessRuleController.cs` (`MalformedId`), `Services/FinalQuoteService.cs`, `Data/FinalQuoteStore.cs`, `Domain/FinalQuoteRules.cs` y los DTO de lectura en `Dtos/FinalQuoteDtos.cs`.
- `src/Knock.Gateway/appsettings.json` (las dos rutas de lectura).
- `tests/UnitTest/Requests/Spec063VigenciaTests.cs`, `tests/IntegrationTest/Requests/Spec063LecturaTests.cs` (MongoDB real), `tests/SecurityTest/Requests/Spec063LecturaSeguridadTests.cs` y `tests/ContractTest/Spec063ContractTests.cs`.
- `docs/openapi.v1.json`, `docs/endpoints.md` y una entrada en `docs/memoria/`.

## Dependencias
- Specs 049 (modelo, estados y vigencias), 050 (la visita), 021 y 022 (acceso a la visita), 002 (R-10, ids mal formados), 009 y 011 (límites y registros: el texto del técnico no se registra).
- Código ya en `sprint-05`: `FinalQuoteStore`, `FinalQuoteService`, `VisitService`. Sin dependencias nuevas.
- Se coordina con la spec 064, que comparte la validación del `id` de la visita.

## Orden y paralelismo
1. Reglas de vigencia con unitarias (T-01).
2. Las dos lecturas (T-02 y T-03) se pueden hacer a la vez.
3. Validación del `id`, encabezados y seguridad negativa (T-04), luego contrato y documentación (T-05) y los gates (T-06).
4. Enmienda del 400 (T-07), junto con la tarea equivalente de la spec 064.

## Verificación
- `python scripts/sdd_lint.py --trace 063` sin faltantes (CA-01 a CA-11); gates de `AGENTS.md §5`; `docs/memoria/` al día.
- Las pruebas de integración y de seguridad las confirma el CI.
