# 057 — tareas

> Estado: en curso (KNOCK-87). T1 a T3 y el cableado de T4 y T5 hechos: `Enviar` programa las tareas en la misma transacción, el purgador de blobs real (`TrustVerificationBlobPurger`) reemplaza a `NoVerificationBlobs` y la baja de cuenta llama a `PurgeAccountAsync` (spec 039). Sin cuenta de almacenamiento privado configurada el borrado de blobs no hace nada (no hay fotos); el cliente real de Azure Blob y de Key Vault queda con bloqueo: costo.

> Avance 2026-11-29 (KNOCK-87, pruebas de integración): TC-HU-068-01, 04, 05 y 09 ya tienen prueba en `tests/IntegrationTest/Trust/` (`Spec057PurgaTests`, `Spec057ConcurrenciaTests`, `Spec057AuditoriaTests`, `Spec057CopiasTests`), con MongoDB real, Azurite real y las rutas reales del panel. Límites: Azurite no firma SAS de delegación, así que el «enlace ya emitido» de TC-09 es un SAS de cuenta del emulador sobre el mismo blob; y TC-05 queda **parcial**: el registro no lleva `razon` (§5 lo pide, pero la spec 033 R-23 fija los campos de `panel_auditoria` y no la incluye) y la decisión del panel deja `verificacion_decidida`, no `verificacion_purgada`. Duda abierta para quien firma la spec.

## T1 — Campos y script de la purga [BD]
- **Crear:** `db/057-identity-verificaciones-purga.js` (idempotente); `Spec057InvariantesTests`.
- **Modificar:** el modelo de `verificaciones` (`alertadaEn`, `purgadaEn`, `razonPurga`).
- **Verificar:** `dotnet test tests/DatabaseTest` (TC-HU-068-08).
- **No hacer:** editar el script de la spec 025.
- **Agente:** `db-builder`.

## T2 — Servicio de purga [Back]
- **Crear:** `PurgaDeVerificacion` con transición condicionada, destrucción de llave, borrado de blobs, auditoría y evento.
- **Modificar:** `VerificacionStore`, `FotoVerificacionStore`.
- **Verificar:** unitarias e integración de TC-HU-068-01, 05, 06, 07, 09, 10. *(2026-11-29: integración de 01, 05 —parcial, sin `razon`— y 09 hecha.)*
- **No hacer:** borrar blobs o llaves desde otro lugar; registrar rutas, CURP o llave.
- **Agente:** `api-builder`. **Depende de:** spec 025 T-01, T-03, T-04.

## T3 — Manejadores de tarea y programación [Back]
- **Crear:** `AvisarAlVerificadorHandler`, `BorrarFotosDeVerificacionHandler`, eventos.
- **Modificar:** `VerificacionService.Enviar` (programa ambas tareas en la misma transacción) y el registro de manejadores.
- **Verificar:** TC-HU-068-02, 03, 04, 13 con `TimeProvider` falso y dos instancias. *(2026-11-29: TC-HU-068-04 hecha con dos hosts sobre la misma base.)*
- **No hacer:** tipos de tarea nuevos fuera del catálogo de la spec 054.
- **Agente:** `api-builder`. **Depende de:** T2 y spec 054 (ejecutor de Identidad).

## T4 — Decisión y baja de cuenta [Back]
- **Modificar:** `VerificacionDecisionService` (purga al decidir) y el manejador de `EliminarCuenta` (spec 039).
- **Verificar:** TC-HU-068-01 y 11. *(2026-11-29: TC-HU-068-01 hecha por la ruta real de decisión, aprobada y rechazada.)*
- **No hacer:** crear el endpoint de decisión (es de la spec 053 / HU-067).
- **Agente:** `api-builder`. **Depende de:** T2.

## T5 — Seguridad negativa y registros [Pruebas]
- **Crear:** `Spec057AccesoTests`, `Spec057RegistrosTests`; regla de arquitectura de borrado único. (Enmienda 2026-11-29: esas dos clases no existen; los nombres vigentes están en la nota de enmienda de la spec.)
- **Verificar:** TC-HU-068-12 y 14; `semgrep scan --config .semgrep/semgrep.yaml --error`.
- **Agente:** `api-builder`; revisa `security-reviewer`.

## T6 — Documentación y cierre
- **Modificar:** `docs/events.md`, `Memoria.md`, spec conciliada con las rutas reales de prueba.
- **Verificar:** gates de `AGENTS.md §5`, `traceability-clerk` sin drift.
- **Agente:** `docs-keeper`.
