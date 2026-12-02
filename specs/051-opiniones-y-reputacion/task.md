# Tareas 051 — Opiniones y reputación del técnico

> **Estado (resumen de la tabla, 2026-11-29):** 8 hechas (T-00, T-01, T-02, T-03, T-04, T-05, T-06, T-07); 1 pendiente (T-08). El detalle y la evidencia de cada una están en su fila.
> «Depende de» = tareas que deben estar fusionadas antes; «Paralelo con» = tareas que se pueden trabajar a la vez.

| Tarea | Qué se hace | Cubre | Depende de | Paralelo con | Responsable sugerido | Estado |
|---|---|---|---|---|---|---|
| T-00 | Prerrequisitos que hoy no existen y no son parte de esta spec: Moderación de la spec 031 y entrega de imágenes de la 032 (hoy no implementadas); Tareas de cierre del ejecutor de la 054 (hoy no implementado) | §8 | — | T-01 | por asignar | hecha |
| T-01 | Script de `db/` con colecciones e índices de §6 y prueba de base de datos | §6 | — | T-02 en adelante (con datos de prueba) | por asignar | hecha |
| T-02 | `GET /api/v1/tecnicos/{id}/opiniones` (OPI-01): DTO, validador, servicio, almacén, controlador y pruebas | R-01 a R-05 · CA-01 a CA-06 | T-01 | otras rutas | por asignar | hecha; CA-01 y CA-23 en `Spec051OpinionesHttpTests` (solo CI): orden, distribución y marca `anonimizada`; quién pone la marca al eliminar la cuenta no está en esta prueba |
| T-03 | `POST /api/v1/visitas/{id}/opinion` (OPI-02): DTO, validador, servicio, almacén, controlador y pruebas | R-06 a R-08 · CA-07 a CA-12 | T-01 | otras rutas | por asignar | hecha; CA-11 en `Spec051OpinionesHttpTests` (solo CI) |
| T-04 | `POST /api/v1/opiniones/{id}/respuesta` (OPI-03): DTO, validador, servicio, almacén, controlador y pruebas | R-09 a R-11 · CA-13 a CA-18 | T-01 | otras rutas | por asignar | hecha; CA-14 y CA-17 en `Spec051OpinionesHttpTests` (solo CI) |
| T-05 | Reglas de negocio específicas de la spec (estados, plazos y límites) | R-12 a R-17 · CA-19 a CA-24 | T-01 | otras rutas | por asignar | hecha |
| T-06 | Transversales: `sub` del token, registros sin datos personales, 429 y 413, sin `Idempotency-Key` | R-18 a R-21 · CA-25 a CA-28 | T-02 a T-05 | T-07 | por asignar | hecha |
| T-07 | OpenAPI, `docs/endpoints.md` y `docs/rate-limit-matrix.md` | §5 | T-02 a T-05 | T-06 | por asignar | hecha |
| T-08 | Gates, `Memoria.md` y revisión de par | §12 | todas | — | por asignar | pendiente |
| T-09 | Aviso `opinion_nueva` al técnico: `OpinionCreada` sale de `sin_destino`, `EntregaOpinionNueva` en la bandeja de Mercado, tipo en el catálogo de Mensajería, contrato y documentación | AVI-01 a AVI-03 · CA-E01 a CA-E04 (enmienda del 2026-12-01) | T-02 | — | por asignar | hecha en rama (KNOCK-133): unitarias `Spec051AvisoOpinionNuevaTests`, seguridad `Spec051AvisoOpinionNuevaTests` (Mensajería), integración `Spec051TransversalesTests` (CA_051_E01; las corre el CI) |

## Definición de terminado
- Los criterios de aceptación de `spec.md` están cubiertos por pruebas en verde.
- El CI está en verde, un par revisó el cambio y `Memoria.md` está al día.
