# Plan 064 — El técnico no se presentó (KNOCK-266)

> Parte de `spec.md` (estado Aprobada, con las enmiendas del 2026-11-24 y 2026-11-29). Redactado el 2026-11-29 a partir de la spec y de lo que ya hace el código de `sprint-05`; no agrega requisitos.

## Enfoque
Una ruta simétrica a «cliente ausente» (spec 050 R-13 y R-27) sin colecciones ni índices nuevos: `quienFalto` ya existe en `visitas` y admite también `tecnico`.
1. **Regla de ventana y estado.** `VisitScheduleRules.CanReportTechnicianAbsent` (de 15 minutos a 2 horas después de la hora de la cita, con la visita `confirmada` y sin llegada) e `IsTechnicianAbsentRecorded` para la repetición idempotente, con unitarias.
2. **Cambio atómico.** `VisitScheduleStore.MarkTechnicianAbsentAsync` hace una actualización condicionada (`estado = no_presentado`, `quienFalto = tecnico`, `actualizadoEn`) y escribe `TecnicoNoSePresento` (solo identificadores) en el buzón de salida en la misma transacción; repetir con la visita ya marcada responde 200 sin segundo evento.
3. **Servicio y ruta.** `VisitScheduleService.TechnicianAbsentAsync` (con `KeyedGate` y 404 uniforme para el técnico, una persona ajena o una visita inexistente) y `VisitScheduleController.TechnicianAbsent` en `POST /api/v1/visitas/{id}/tecnico-ausente`; sin cuerpo y con la política `visitas-cambios` (20 por minuto). Un `id` mal formado responde 400 `invalid_id` (enmienda del 2026-11-24, `MalformedId`). La visita deja de ser `confirmada`, así que `POST /visitas/{id}/llegada` responde su 409 habitual.
4. **Aviso al técnico.** `EntregaTecnicoNoSePresento` (bandeja de Mercado) entrega a `POST /api/v1/interno/avisos` el tipo `tecnico_no_se_presento` (catálogo de la spec 037: categoría `visitas`, rol `tecnico`, `recurso` = `visitaId`) con texto fijo y sin penalización ni cambio de reputación (D-01).
5. **Gateway y contrato.** Ruta `mercado-visita-tecnico-ausente` (las rutas de `visitas` se declaran una por una), OpenAPI regenerado y documentación.

## Archivos que se crean o cambian
- Mercado, módulo `Requests`: `Controllers/V1/VisitScheduleController.cs`, `Controllers/BusinessRuleController.cs`, `Services/VisitScheduleService.cs`, `Data/VisitScheduleStore.cs` y `Domain/VisitScheduleRules.cs`.
- Mercado, `Common/Bandeja/EntregaTecnicoNoSePresento.cs` y su registro en `Hosting/ModulesExtensions.cs`; Mensajería, `Modules/Avisos/Domain/AvisoRules.cs` (tipo `tecnico_no_se_presento`).
- `src/Knock.Gateway/appsettings.json` (ruta `mercado-visita-tecnico-ausente`).
- `tests/UnitTest/Requests/Spec064VentanaTests.cs` y `Spec064EntregaAvisoTecnicoTests.cs`, `tests/UnitTest/Messaging/Spec064AvisoTecnicoTests.cs`, `tests/IntegrationTest/Requests/Spec064TecnicoAusenteTests.cs` y `Spec064TecnicoAusenteSeguridadTests.cs` (MongoDB real), `tests/SecurityTest/Messaging/Spec064AvisoTecnicoTests.cs` y `tests/ContractTest/Spec064ContractTests.cs`.
- `docs/openapi.v1.json`, `docs/endpoints.md`, `docs/events.md`, `docs/rate-limit-matrix.md` y una entrada en `docs/memoria/`.

## Dependencias
- Specs 021, 022 y 050 (estados, ventana y `quienFalto`), 037 y 054 (aviso y buzón de salida), 002 (R-10), 009 y 011.
- Código ya en `sprint-05`: `VisitScheduleService`, `VisitScheduleStore`. Sin dependencias nuevas.
- Comparte con la spec 063 la validación del `id` de la visita.

## Orden y paralelismo
1. Regla de ventana (T-01), luego el almacén con el evento (T-02) y la ruta (T-03).
2. Límite y aviso de texto fijo (T-04) y contrato con documentación (T-05), que se pueden hacer a la vez una vez existe la ruta.
3. Gates y memoria (T-06) y la enmienda del 400 junto con la spec 063 (T-07).

## Verificación
- `python scripts/sdd_lint.py --trace 064` sin faltantes (CA-01 a CA-09); gates de `AGENTS.md §5`; `docs/memoria/` al día.
- Las pruebas de integración y de seguridad las confirma el CI.
