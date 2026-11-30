# KNOCK-50 · Eventos sin destino en Identidad, limpieza única y documentación (spec 054, enmienda 2026-11-29)

## Qué cambió

- Identidad: `OutboxReglas.TiposSinDestino` (exactamente `VerificacionSinRevisarAlertada` y `FotosDeVerificacionBorradas`) y `EntregaInternaHttp.TiposConEntrega` (los tipos que el `switch` de la entrega atiende, más `ApelacionResuelta`). `OutboxStore.AddAsync` escribe un tipo sin destino ya en `sin_destino`, con `intentos = 0`, `creadoEn`, `actualizadoEn` y `limpiarEn = creadoEn + 14 días`, sin `programadaPara` ni reserva, en la misma transacción y con el mismo `_id`, y suma 1 en `knock.procesos.sin_destino` (`ProcesosMetrics.RecordNoDestination("outbox", tipo)`) solo si creó el documento. El procesador no cambia: su reserva exige `pendiente` (o `en_proceso` vencido), así que nunca toma un `sin_destino`.
- `db/054-z-outbox-sin-destino.js`: limpieza única de lo acumulado, en ensayo por omisión (cuenta por servicio y tipo) y con escritura solo con `KNOCK_CONFIRMAR=si`. No se ejecutó contra ninguna base real.
- Pruebas: unitaria `tests/UnitTest/Identity/Spec054SinDestinoTests.cs` y de arquitectura `tests/ArchitectureTest/Spec054SinDestinoIdentidadTests.cs` (CA-27), integración `tests/IntegrationTest/Identity/Spec054SinDestinoTests.cs` (CA-26, CA-28, CA-30) y base de datos `tests/DatabaseTest/Scripts/Spec054SinDestinoScriptTests.cs` (CA-31).
- `docs/events.md` (sección «Eventos sin destino» y cada tipo de las dos listas marcado) y `docs/observabilidad.md` (estado, instrumento y «qué está en alerta»).

## Por qué

- Los dos eventos de Identidad no tenían entrega: se reintentaban cinco veces, terminaban `fallido` y alertaban de un fallo que no existe. Ahora quedan como registro de auditoría con un estado final propio.
- `TiposConEntrega` existe para que la prueba de arquitectura compare dos listas explícitas; la unitaria comprueba que cada tipo de esa lista lo acepta de verdad la entrega HTTP (202) y que los sin destino no generan llamada, para que la lista no se separe del `switch`.
- La prueba de arquitectura descubre los tipos que escribe Identidad leyendo el IL (`ldstr`) fuera de `OutboxReglas` y `EntregaInternaHttp`: las constantes se copian en quien las usa, así que un tipo nuevo escrito en cualquier módulo aparece sin mantener otra lista a mano.
- La métrica se cuenta solo cuando el `upsert` crea el documento: repetir la operación no la infla. Se cuenta al escribir, antes de confirmar la transacción; si esta se aborta, la cuenta ya sumó (sin efecto en alertas).

## A evitar

- Agregar un tipo de evento en Identidad sin ponerlo en `TiposConEntrega` (con su entrega en el `switch`) o en `TiposSinDestino`: la prueba CA-27 falla. Si se le da consumo a uno de los sin destino, la spec que lo defina lo quita de `TiposSinDestino`.
- Ejecutar `db/054-z-outbox-sin-destino.js` con `KNOCK_CONFIRMAR=si` contra la base real sin la confirmación expresa del responsable del proyecto. Por su nombre numerado, `db/entrega.js` lo carga en cada entrega; sin la variable solo cuenta.
- Reusar en otro script numerado los nombres globales `sinDestino*` (entrega.js carga todos en el mismo ámbito).

## Decidido

- En el script, los `CotizacionEnviada` antiguos (`_id` ObjectId) se mueven solo desde `pendiente` o `en_proceso`, los estados de origen de Mercado: la enmienda no les da estados propios y así no se toca un `fallido` de un tipo con entrega.
- La prueba CA-30 llama al manejador real `AvisarAlVerificadorHandler` y al almacén real de la purga (`VerificationPurgeStore.PurgeAsync`) sin el servicio `PurgaDeVerificacion`, porque este solo agrega la auditoría del panel y el borrado de blobs, que ya prueban la spec 057 y la 025.
