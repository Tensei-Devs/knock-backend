# Tareas 048 — Solicitudes y cotizaciones: ampliar, archivos, referencia de mercado y cotizaciones del técnico

> **Estado (resumen de la tabla, 2026-11-29):** 8 hechas (T-00, T-01, T-02, T-03, T-04, T-05, T-06, T-07); 1 parcial (T-08). El detalle y la evidencia de cada una están en su fila.
> «Depende de» = tareas que deben estar fusionadas antes; «Paralelo con» = tareas que se pueden trabajar a la vez.

| Tarea | Qué se hace | Cubre | Depende de | Paralelo con | Responsable sugerido | Estado |
|---|---|---|---|---|---|---|
| T-00 | Prerrequisitos que hoy no existen y no son parte de esta spec: Oleadas y tarea `RepartirOleada` de la spec 028 (hoy no implementadas); Bandeja de salida de la spec 054 para el evento `CotizacionElegida` (hoy no implementada) | §8 | — | T-01 | por asignar | hecha (conciliado 2026-11-24): las oleadas de la 028 y la bandeja de la 054 existen, y `CotizacionElegida` ya se publica (`ChoiceStore`, en la misma transacción de la elección) y la consume Mensajería (`InternoEventosController`); pruebas `Spec048CotizacionElegidaTests` y `Spec021EleccionTests` (integración, solo CI) |
| T-01 | Script de `db/` con colecciones e índices de §6 y prueba de base de datos | §6 | — | T-02 en adelante (con datos de prueba) | por asignar | hecha |
| T-02 | `POST /api/v1/solicitudes/{id}/ampliar` (SOL-05): DTO, validador, servicio, almacén, controlador y pruebas | R-01 a R-03 · CA-01 a CA-06 | T-01 | otras rutas | por asignar | hecha: `AmpliarController`, `RepartoStore.ExtendAsync` y marca `ampliadaHacia`; pruebas `Spec048AmpliarTests` (CA-01 a CA-06, CA-17, CA-18, CA-22 a CA-25) |
| T-03 | `GET /api/v1/cotizaciones/referencia-mercado` (COT-03): DTO, validador, servicio, almacén, controlador y pruebas | R-04 a R-06 · CA-07 a CA-11 | T-01 | otras rutas | por asignar | hecha: `MarketReferenceController`, `MarketReferenceService`, `MarketReferenceStore` y `MarketReferenceMath`; pruebas `Spec048ReferenciaMercadoTests` y `Spec048MarketReferenceMathTests` (CA-07 a CA-11, CA-19) |
| T-04 | `GET /api/v1/tecnicos/me/cotizaciones` (COT-05): DTO, validador, servicio, almacén, controlador y pruebas | R-07 a R-09 · CA-12 a CA-16 | T-01 | otras rutas | por asignar | hecha |
| T-05 | Reglas de negocio específicas de la spec (estados, plazos y límites) | R-10 a R-14 · CA-17 a CA-21 | T-01 | otras rutas | por asignar | hecha: 409 `request_not_extendable`, mínimo de 10 cotizaciones, oleadas máximas de la 028 y estados de COT-05 (CA-17 a CA-20) |
| T-06 | Transversales: `sub` del token, registros sin datos personales, 429 y 413, sin `Idempotency-Key` | R-15 a R-18 · CA-22 a CA-25 | T-02 a T-05 | T-07 | por asignar | hecha: `sub` del token, sin datos personales en errores, 429 con `Retry-After`, 413 y sin `Idempotency-Key` (CA-22 a CA-25) |
| T-07 | OpenAPI, `docs/endpoints.md` y `docs/rate-limit-matrix.md` | §5 | T-02 a T-05 | T-06 | por asignar | hecha (conciliado 2026-11-24): `docs/openapi.v1.json` regenerado sin diferencias, `docs/endpoints.md` (ampliar, referencia de mercado y cotizaciones propias) y `docs/rate-limit-matrix.md` (`solicitudes-ampliar` 10/h y `cotizaciones-referencia` 30/min) ya incluyen las rutas |
| T-08 | Gates, `Memoria.md` y revisión de par | §12 | todas | — | por asignar | parcial: gates y `Memoria` en `docs/memoria/2026-11-22-KNOCK-266-spec-048-ampliar-referencia.md`; falta la revisión de par |

## Definición de terminado
- Los criterios de aceptación de `spec.md` están cubiertos por pruebas en verde.
- El CI está en verde, un par revisó el cambio y `Memoria.md` está al día.
