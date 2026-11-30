# KNOCK-50 · Eventos sin destino en Mercado (spec 054, enmienda 2026-11-29)

## Qué cambió

- `src/Knock.Market.Api/Common/Bandeja/DocumentoDeBandeja.cs`: `TiposSinDestino` (los 12 tipos de la enmienda) y `Nuevo(...)`, el único lugar que arma el documento de `outbox` en Mercado. Un tipo de la lista se escribe ya `sin_destino`, con `intentos = 0`, `actualizadoEn = creadoEn` y `limpiarEn = creadoEn + 14 días`, sin `programadaPara` ni `reservadaHasta`; cualquier otro sigue `pendiente`. `Escrito(tipo)` suma 1 en `knock.procesos.sin_destino` después del insert.
- `MongoOutbox`, `ReviewStore` y `TradeAdminStore` usan ese constructor; el insert sigue en la misma transacción y con el mismo `_id`. `BandejaStore`, el despachador y `ConsultaDeAlertasMongo` no cambian: sus filtros ya dejan fuera `sin_destino`.
- Pruebas: unitaria `tests/UnitTest/Requests/Spec054SinDestinoMercadoTests.cs` (CA-26, CA-32), arquitectura `tests/UnitTest/Architecture/Spec054SinDestinoArquitecturaTests.cs` (CA-27), integración `tests/IntegrationTest/Requests/Spec054SinDestinoMercadoTests.cs` (CA-26, CA-28) y `tests/IntegrationTest/Identity/Spec054AlertasTests.cs` (CA-29). `Spec020SolicitudesTests` ahora espera `SolicitudCreada` en `sin_destino`.

## Por qué

- Esos 12 tipos no tienen entrega registrada: se quedaban `pendiente` para siempre, la alerta de atraso los contaba a los 10 minutos y la reserva filtraba entre ellos.
- `DocumentoDeBandeja` vive en `Common/Bandeja` y solo arma un `BsonDocument`, porque los tres escritores están en módulos distintos y la regla de arquitectura prohíbe `IMongoCollection` fuera de `Modules/*/Data`.
- La prueba CA-27 toma las entregas registradas de la DI real (`AddKnockModules`) y los tipos escritos del código fuente de los puntos de escritura: un tipo nuevo sin clasificar la hace fallar.

## A evitar

- Escribir en `outbox` de Mercado sin `DocumentoDeBandeja.Nuevo` (lo vigila `Todo_Escritor_De_Outbox_Usa_El_Documento_Comun_CA_054_27`).
- Dejar un tipo nuevo sin entrega y fuera de `TiposSinDestino`: queda `pendiente` y alerta (es la red de seguridad, no un estado aceptable).
- Dentro de `WithTransactionAsync` el driver puede reintentar la transacción y el contador sumar de más; solo afecta al volumen, no a alertas ni estados.
