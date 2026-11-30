# KNOCK-87 · Pruebas de integración de la spec 057 (TC-HU-068-01, 04, 05 y 09)

## Qué cambió

- Cuatro clases nuevas en `tests/IntegrationTest/Trust/`, con los nombres de §2 de la spec: `Spec057PurgaTests` (01, aprobada y rechazada), `Spec057ConcurrenciaTests` (04), `Spec057AuditoriaTests` (05) y `Spec057CopiasTests` (09), más el apoyo `Spec057Mundo`.
- Corren con MongoDB real (documentdb-local), Azurite real con el `AzureVerificationBlobStore` de producción, las rutas reales del panel (decisión y apertura) y el ejecutor real de tareas. La verificación se siembra con el código de producción: llave de `CifradoDeVerificacion`, fotos confirmadas por `FotoVerificacionStore.ConfirmAsync` y tareas de `VerificationPurgeScheduler`.
- TC-04 usa dos hosts de Identidad sobre la misma base, cada uno con su ejecutor.
- No cambia código de producción. `task.md` registra el avance.

## Por qué

- La enmienda del 2026-11-29 dejó a la vista que 01, 04, 05 y 09 no tenían prueba nombrada.

## A evitar

- Dar TC-05 por completo: el registro de auditoría no lleva `razon` (la spec 057 §5 la pide, pero la spec 033 R-23 fija los campos de `panel_auditoria`) y la decisión del panel deja `verificacion_decidida`, no `verificacion_purgada`. Hace falta que decida quien firma la spec.
- Leer el «enlace ya emitido» de TC-09 como un SAS de delegación: Azurite no los firma, así que la prueba usa un SAS de cuenta del emulador sobre el mismo blob.

## Verificación

- Las cinco ejecuciones pasan. TC-04 pasó tres veces seguidas.
- Al quitar el borrado de la cuarentena y la destrucción de la llave al decidir, fallan TC-01 y TC-09; después se restauró el código.
- Suites 025, 053, 054 y Trust de integración: 120 en verde. Arquitectura: 68 en verde. `dotnet format` y `jscpd` sin hallazgos. `sdd_lint.py`: OK.
