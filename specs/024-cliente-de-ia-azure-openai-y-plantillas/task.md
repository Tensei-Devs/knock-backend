# Tareas 024 — Cliente de IA con Azure OpenAI y plantillas locales de respaldo

> **Estado (resumen de la tabla, 2026-11-29):** 3 hechas (T-02, T-04, T-05); 2 parciales (T-01, T-06); 1 pendiente (T-07); 1 con otro estado (T-03). El detalle y la evidencia de cada una están en su fila.
> «Depende de» = tareas que deben estar fusionadas antes; «Paralelo con» = tareas que se pueden trabajar a la vez.

| Tarea | Qué se hace | Cubre | Depende de | Paralelo con | Responsable sugerido | Estado |
|---|---|---|---|---|---|---|
| T-01 | Decidir el tope de tokens y actualizar el ADR-008 (N-5) | R-07, R-09 | — | todas | José Julián | parcial: decisión PROVISIONAL (topes 20 000 por persona y 200 000 globales por día, 800 tokens de salida por llamada, `Asistente:Habilitado` apagado); falta que José la valide y actualice el ADR-008 |
| T-02 | Módulo `Assistant`, `IAiClient`, `AddAssistantModule()` y prueba de arquitectura del SDK | R-01, R-15, R-16 · CA-12 | — | T-03, T-04 | José Julián | hecha: módulo `Assistant`, `IAiClient`, `AddAssistantModule()` y prueba de arquitectura (`Spec024ArquitecturaTests`); sin paquete del SDK (cliente REST) |
| T-03 | `FiltroDatosPersonales` y validación de imágenes por `archivoId` (unitarias y mutación) | R-02 a R-04 · CA-01 a CA-03, CA-16 | spec 020 T-01 (solo para imágenes) | T-02, T-04 | Guillermo | en curso (filtro de datos personales hecho: CA-01 a CA-03 y CA-13; falta la validación de imágenes por `archivoId`, CA-16, y las pruebas de mutación) |
| T-04 | `ConsumoIaStore` (reserva y ajuste atómicos) y `UsoIaStore` con `db/` | R-07, R-08, R-12 · CA-05 a CA-07, CA-11, CA-14 | — | T-02, T-03 | Alexis | hecha (integración con proveedor y plantilla corresponde a T-06) |
| T-05 | `ProveedorIa` (tiempo máximo, reintento, cortacircuito, salida estructurada) y `PlantillaIa` con plantillas y prompts versionados | R-05, R-06, R-10, R-11, R-13, R-14 · CA-04, CA-09, CA-10 | T-02 | T-03, T-04 | José Julián | hecha (unitarias con servidor simulado): `ProveedorIa` (10 s, un reintento, cortacircuito de 60 s, JSON estricto), `PlantillaIa`, prompts `v1` y plantillas incrustados |
| T-06 | `AiClient`: orquestación, apagado por omisión, registro de uso; pruebas de integración con el simulador | R-09 · CA-08, CA-13, CA-15 | T-03, T-04, T-05 | — | José Julián | parcial: `AiClient` y pruebas unitarias con dobles (CA-03 a CA-11, CA-13 a CA-16); integración con Redis y MongoDB reales solo en CI y aún no escrita; imágenes por `IMediaApi` pendientes de spec 020 T-01 |
| T-07 | Evaluación de `Azure.AI.OpenAI` en `Memoria.md`, gates y revisión de par | §12 | T-06 | — | José Julián (revisa Alexis) | pendiente |

## Definición de terminado
- Los criterios de aceptación de `spec.md` están cubiertos por pruebas en verde.
- El CI está en verde, un par revisó el cambio y `Memoria.md` está al día.
