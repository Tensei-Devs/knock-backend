# Tareas 027 — Buscar un experto por texto

> **Estado:** T-01 a T-04, T-07, T-09 y T-10 hechas; T-05 y T-08 parciales; T-06 hecha (gateway, KNOCK-66).
> **Responsable sugerido de la historia:** Alexis (KNOCK-66). Revisión de par: Guillermo.

| Tarea | Qué se hace | Cubre | Depende de | En paralelo con | Responsable sugerido | Estado |
|---|---|---|---|---|---|---|
| T-01 | Script de `db/` con `sinonimos`, `catalogo_meta`, `busquedas_sin_resultado` (TTL 90 días) e índices de `tecnicos`; semilla de sinónimos; carga en `entrega.js` | R-12, R-13 · CA-03, CA-14 | — | T-02, T-06 | Alexis | hecha |
| T-02 | Ampliar `SearchNameNormalizer` y escribir `InterpretadorDeConsulta` con sus unitarias | R-02, R-04, R-05 · CA-02, CA-05, CA-06 | — | T-01, T-06 | Alexis | hecha |
| T-03 | Escribir `OrdenDeResultados` y `CursorDeBusqueda` (huella, tope de 100) con unitarias | R-09, R-11 · CA-08, CA-10, CA-11 | — | T-01, T-02 | Alexis | hecha |
| T-04 | Escribir `BusquedaStore` (`$geoNear`, filtros de estado, cobertura, prefijos, conteo anónimo) con integración | R-06, R-07, R-08, R-12, R-15 · CA-04, CA-07, CA-09 | T-01 | T-05 | Alexis | hecha |
| T-05 | Escribir `BusquedaService`: coordinación, caché de 30 s, filtro de datos personales (spec 024) antes de contar, 503 | R-03, R-10, R-12, R-13, R-16 · CA-01, CA-03, CA-13, CA-14, CA-15, CA-17 | T-02, T-03 | T-04 | Alexis | parcial |
| T-06 | Política `busqueda` en el gateway (30 por minuto por `sub`) y ruta a Mercado | R-14 · CA-16 | — | T-01 a T-03 | Guillermo | hecha (KNOCK-66): política `busqueda` de 30 por minuto por `sub` con contador en Redis y ruta `mercado-busqueda` en el gateway. Prueba: `GatewaySecurityTests.SearchRoute_HasItsOwnLimitPerPerson_AndNeedsASession_CA_027_16` y `GatewayRoutingTests` |
| T-07 | `BusquedaController`, DTOs y `BusquedaQueryValidator` (parámetros repetidos, `limit`, `q`) | R-01, R-02, R-03 · CA-12 | T-05 | — | Alexis | hecha |
| T-08 | Pruebas de integración y seguridad negativa de punta a punta; registros sin datos | R-01 a R-16 · CA-01 a CA-18 | T-04, T-06, T-07 | T-09 | Alexis | parcial |
| T-09 | Prueba de rendimiento con 200 técnicos (sin cobertura) | R-15 · CA-19 | T-04, T-05 | T-08 | Alexis | hecha (evidencia local; prefijo como filtro, ver `docs/evidencia/knock-66-busqueda-rendimiento.md`) |
| T-10 | Regenerar OpenAPI de Mercado, `docs/endpoints.md`, `docs/rate-limit-matrix.md` y `Memoria.md` | R-01, R-14 | T-07 | T-08, T-09 | Alexis | hecha |

**Qué bloquea:** T-04 espera el script (T-01); T-07 espera el servicio (T-05); T-08 es la última de código. **Qué va en paralelo:** T-01, T-02, T-03 y T-06 arrancan el mismo día y no se pisan (archivos distintos).

**T-05 parcial:** falta integrar el filtro real de la spec 024 (T-03); el #118 no se fusiona sin él. El servicio usa paginación por clave y el sustituto falla cerrado. El contexto y la respuesta se cachean 30 s con generación compartida invalidada por `entrega.js`; otras vías de escritura deben invalidarla también. Las semillas actuales de colonias no traen `activo` y R-03 lo exige: el servicio las rechazaba hasta conciliar el modelo y las semillas. **Conciliado el 2026-11-30 (KNOCK-66):** el recorrido real contra dev recibió 422 al buscar; ahora una colonia existente cuenta como activa salvo que tenga `activo: false`, como ya decide el plan de la spec 020 (el catálogo de colonias no tiene indicador de «activa»). No se cambian datos ni semillas. El controller de T-07 conecta el mapeo HTTP; la ruta del gateway y su política `busqueda` por `sub` siguen pendientes de T-06 (Guillermo). Falta verificar la configuración del cursor en el despliegue.

**T-08 parcial (KNOCK-266, pruebas nuevas en CI):** `Spec027BusquedaCierreTests` agrega por HTTP, con MongoDB y Redis reales, CA-02 (variantes y error), CA-03 (no entendido, sin `sub`), CA-04 (nombre; suspendido u oculto no aparece), CA-05, CA-06, CA-07, CA-09 y CA-15 (encabezado y segunda respuesta desde la caché). Siguen sin afirmarse el conteo de CA-03 y CA-14 (falta el filtro real de 024) y T-05 sigue parcial por esa misma razón; fusionadas en el PR #311 (`Spec027BusquedaCierreTests`); esos casos están escritos y fusionados, aún sin corrida verde registrada en el CI de `sprint-05`. T-08 sigue parcial por CA-03 (conteo) y CA-14, que dependen del filtro real de 024, y por CA-16 completo, que depende del gateway.

**T-08 anterior:** pruebas HTTP directamente contra Market, sin gateway: T-06 deja pendiente el límite y el flujo completo de CA-16. CA-03 y CA-14 necesitan el filtro real de 024; CA-19 se verificó localmente en T-09. CA-18 comprueba registros con y sin resultado y textos sintéticos; CA-11 cubre cursor de otra consulta y versión. El cursor no está ligado al usuario: R-11 y R-13 definen consulta y resultado no personal; rechazarlo por otro usuario requiere decisión y enmienda, no se da por probado. Las coincidencias de `--trace` por nombre no demuestran cobertura integral ni ejecución.

## Definición de terminado
- Los criterios de aceptación de `spec.md` están cubiertos por pruebas en verde.
- El CI está en verde, un par revisó el cambio y `Memoria.md` está al día.
