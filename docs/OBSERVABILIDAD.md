# Observabilidad de la API (TT-OBS-01, KNOCK-51)

La API emite trazas, métricas y logs con OpenTelemetry en todos los entornos. Solo los exporta a Application Insights cuando existe la variable `APPLICATIONINSIGHTS_CONNECTION_STRING`. Código: `src/Knock.Api/Hosting/ObservabilityExtensions.cs` y `TelemetryRedactor.cs`. Spec: `specs/TT-OBS-01-observabilidad-application-insights-y-sentry/spec.md`.

## Configuración

| Clave | Dónde | Valor |
|---|---|---|
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | Variable de entorno; en Container Apps, referencia a un secreto de Key Vault | Cadena del recurso. **Nunca** en `appsettings*.json`, en el repositorio, en logs ni en el PR. Sin valor (Development, pruebas) no se exporta nada. |
| `Observability:ServiceName` | `appsettings.json` | `knock-api` (`service.name`, el *cloud role* de Application Insights); Mercado (`Knock.Market.Api`) usa `knock-market` en su `appsettings.json` y por defecto (KNOCK-255) |
| `Observability:SamplingRatio` | `appsettings.json` | `1.0`: 100 % de las trazas; el gasto lo limita el tope diario del recurso (decisión P7) |
| `Observability:EnableLiveMetrics` | `appsettings.json` | `false` (decisión P7) |

El exportador trae por defecto un muestreo de 5 trazas por segundo. El código lo quita (`TracesPerSecond = null`) para que se aplique `SamplingRatio`. También apaga el almacenamiento local de reintentos (`DisableOfflineStorage`), así que no escribe telemetría en el disco del contenedor.

## Qué se envía y qué no

| Señal | Se envía | No se envía |
|---|---|---|
| Spans de servidor | Método, `http.route` (plantilla), `url.path` con la plantilla de `LoggingExtensions.RoutePath` (`/api/v1/test/at/{latitude}/{longitude}`), código de respuesta, `knock.correlation_id` y el evento `exception` con tipo, mensaje y pila redactados | `url.query`, encabezados (`Authorization`, `Cookie`), cuerpos, spans de `/health` y `/health/ready` |
| Spans de cliente (`HttpClient`) | Destino, método, código y `url.full` con los valores de la query como `Redacted` | Valores de la query (`sig` de una URL SAS, tokens) y encabezados |
| Métricas | `http.server.request.duration` y las de ASP.NET Core, Kestrel y `System.Runtime`, con plantilla, método y código | Ruta con valores, query y `X-Correlation-Id` (cardinalidad y privacidad) |
| Logs | Los mismos eventos que Serilog escribe en consola, con sus niveles (`Microsoft.AspNetCore` en `Warning`), sus propiedades (por ejemplo `CorrelationId`) y la excepción como `exception.*` | Lo que Serilog ya filtra («Request starting/finished») y los valores sensibles, que se redactan |

**Redacción** (segunda barrera, la primera es no capturar cuerpos, encabezados ni la query): las claves `lat`, `lon`, `phone`, `celular`, `curp`, `token`, `idToken`, `id_token`, `accessToken`, `access_token`, `refreshToken`, `refresh_token`, `code`, `sig`, `authorization`, `cookie`, `set-cookie`, `password`, `secret`, `email` y `correo` se redactan siempre (como atributo, en `string`, `string[]`, `object[]` o cualquier lista de textos). En texto libre se redactan los correos electrónicos (cualquier `algo@dominio.tld`; agregado en el PR #62, KNOCK-198 y KNOCK-206), los celulares con `+` o `%2B`, los JWT, `Bearer <x>`, la CURP (también en minúsculas), `clave=valor` de esas claves, `Cookie:` y `Set-Cookie:` con todos sus pares, y los **pares** de coordenadas: dos números con 1 a 3 enteros y 4 o más decimales, separados por espacios, `,`, `;` o `/` (`19.4326, -99.1332` y `19.4326,-99.1332` se redactan; `19.4326-99.1332`, sin separador, no). Un número suelto, como el `12.3456 ms` del log de petición, no se toca (decisión P6).

**Mercado.** Desde BUG-005 (KNOCK-255), la consola de Mercado también pasa por `RedactingJsonFormatter`.

**Riesgo aceptado: celular nacional sin `+`.** Un celular de 10 dígitos sin prefijo (`5512345678`, `55 1234 5678`) **no** se redacta en texto libre: un patrón así también taparía ids, folios, marcas de tiempo y duraciones. Se acepta porque HU-001 solo maneja el formato `+52…` y la API no recibe ni escribe celulares de otra forma; las claves conocidas (`phone`, `celular`) se redactan siempre, con cualquier formato. Si un módulo nuevo acepta celulares sin `+`, se revisa esta decisión.

**Statsbeat apagado** (decisión del líder, 2026-11-03): el exportador de Azure Monitor envía por defecto *Statsbeat*, estadísticas internas del SDK (versión, éxito o falla de los envíos) a puntos de Microsoft fuera del recurso de Application Insights, sin datos de las peticiones. Se apaga con `APPLICATIONINSIGHTS_STATSBEAT_DISABLED=true`: la API la fija al registrar los exportadores (solo cuando hay cadena de conexión), así que en producción no hace falta definirla a mano y no se puede dejar encendido por olvido. Lo comprueba el caso 02 (`ExporterRegistrationTests`).

**Contexto de traza:** la API ignora el `traceparent`, el `tracestate` y el `baggage` que llegan en la petición y siempre inicia una traza nueva (decisión P9, hasta que exista el gateway). Las llamadas salientes sí propagan `traceparent`.

## App Check en observación (spec 065)

Solo en la puerta de entrada y solo con `AppCheck:Modo=observe` (por omisión `off`: sin verificación, llamadas ni métricas). Evalúa las rutas de la app (política CORS `knock`), salvo `/hubs/chat` y `OPTIONS`, después del límite por IP: las peticiones que ese límite rechaza no se cuentan.

- **Métrica** `knock.appcheck.requests` (medidor `Knock.Gateway.AppCheck`), etiquetas `resultado` y `ruta` (plantilla). Resultados: `valido`, `ausente`, `invalido`, `vencido`, `app_no_permitida`, `sin_verificador`.
- **Registro** `appcheck_observacion` con `resultado`, `ruta`, `cantidad` y `minuto` (UTC): uno por resultado y ruta cada minuto cerrado, por réplica.
- Ni el token ni sus reclamos se guardan, registran o reenvían a los servicios (el encabezado `X-Firebase-AppCheck` se quita en cualquier modo).
- Si las llaves no se pueden descargar no hay un registro aparte: se ve como `sin_verificador`.

## Registros de consola sin la consulta de la petición (spec 035, KNOCK-186)

Aunque alguien baje el nivel de `Microsoft.AspNetCore` a `Information` o `Verbose`, los registros de consola y de OpenTelemetry de nivel `Information` o menor de estas fuentes no dejan salir la consulta de una petición (coordenadas, texto de búsqueda, códigos postales, tokens). Los de `Warning` o más siguen pudiendo llevarla hasta que se haga la regla de redacción de consultas (T-03). En los cuatro proyectos (gateway, Identidad, Mensajería y Mercado), `LoggingExtensions.AddKnockLogging` agrega, justo después de leer la configuración, un filtro de Serilog (`IsQueryBearingBelowWarning`) que **descarta los eventos por debajo de `Warning`** de estas fuentes y sus subcategorías:

| Fuente | Qué escribía |
|---|---|
| `Microsoft.AspNetCore.Hosting.Diagnostics` | «Request starting» y «Request finished» con la dirección completa y su consulta |
| `Microsoft.AspNetCore.HttpLogging` | el registro HTTP, si alguien lo activara |
| `System.Net.Http.HttpClient*` | «Sending HTTP request» y «Received HTTP response» con la dirección completa |
| `Yarp.ReverseProxy.Forwarder*` | el reenvío del gateway |

- **El filtro está en código:** ningún ajuste de `appsettings` ni variable de entorno vuelve a habilitar esos eventos. Los de `Warning` o más no se descartan y pasan por la redacción del formateador (`RedactingJsonFormatter` con `TelemetryRedactor`), que todavía no redacta `q` ni `cp` (T-03).
- **La petición se registra una sola vez**, con `UseSerilogRequestLogging`: método, plantilla de la ruta (`/api/v1/x/{id}`), código, duración y los identificadores de correlación; nunca la ruta con valores, la consulta, el host ni los encabezados.
- **Pruebas:** `SecurityTest/Logging/Spec035RegistrosTests` arranca Mercado, Identidad y Mensajería con todos los niveles en `Verbose` y falla si algún registro lleva un valor o un nombre de la consulta de prueba (también con una llamada saliente); `IntegrationTest/Gateway/Spec035GatewayRegistrosTests` lo hace con el gateway real y un reenvío; `UnitTest/Hosting/Spec035QueryBearingSourcesTests` fija el comportamiento del filtro en las cuatro copias.
- **Redacción de consultas (R-04):** `TelemetryRedactor` redacta cualquier consulta de URL en el texto de un registro como última barrera (`Spec035RedaccionTests`).
- **Semgrep:** la regla `knock-sin-http-logging` (`.semgrep/semgrep.yaml`, muestra en `.semgrep/muestras/HttpLogging.cs`) bloquea `UseHttpLogging` y `AddHttpLogging`.
- **Redes de confianza (KNOCK-180):** fuera de `Development` los cuatro proyectos no arrancan si `ForwardedHeaders:KnownNetworks` y `ForwardedHeaders:KnownProxies` están vacíos, ni con una red pública o más amplia que /16 (IPv4) o /48 (IPv6); el mensaje nombra la llave, nunca el valor (`Knock.Hosting.ForwardedHeaders.ForwardedHeadersValidator`). El gateway reemplaza `X-Forwarded-For` por la IP que resolvió, fija `X-Forwarded-Proto` y quita `X-Forwarded-Host`, `X-Forwarded-Prefix`, `Forwarded` y `X-Original-For` antes de reenviar (`ForwardedHeadersTransform`). Los hosts de prueba en `Production` fijan `ForwardedHeaders:KnownNetworks:0`.

## `traceId` y `correlationId`

| Campo del error | Formato | En Application Insights |
|---|---|---|
| `traceId` | `00-<trace-id>-<span-id>-<banderas>` (W3C, 55 caracteres; contrato en la §4 de la spec) | `<trace-id>` es el `operation_Id` de la petición, sus dependencias, excepciones y logs |
| `correlationId` | El `X-Correlation-Id` de la respuesta | `customDimensions["knock.correlation_id"]` de la petición y `customDimensions.CorrelationId` de cada log |

El código de soporte que muestra la app es el `<trace-id>` (decisión P1, spec espejo en knock-frontend).

## Consultas KQL de soporte

```kusto
// Por código de soporte (<trace-id> del campo traceId)
union requests, dependencies, exceptions, traces
| where operation_Id == "<trace-id>"
| order by timestamp asc

// Por X-Correlation-Id
requests
| where tostring(customDimensions["knock.correlation_id"]) == "<correlationId>"
| project timestamp, name, resultCode, duration, operation_Id
```

## Alertas

**Spec 011, CA-03:** la alerta de métricas de Terraform usa `requests/failed` con agregación `Count`. Según la [tabla de métricas de Microsoft](https://learn.microsoft.com/azure/azure-monitor/reference/supported-metrics/microsoft-insights-components-metrics), normalmente cuenta respuestas HTTP ≥ 400, excepto 401. Por tanto, un pico de 404 o 422 también puede superar el umbral y dispararla. La decisión de filtrar por `request/resultCode` queda pendiente de Julián; la regla actual no filtra por código.

Las crea el líder a mano en el portal cuando el código esté listo (decisión P4). TT-AZ-02 las pasa a Terraform después. **El costo de cada regla se confirma con la tarifa vigente antes de crearlas** (decisión P3, principio 16).

| Alerta | Consulta (alerta de búsqueda de logs) | Umbral | Ventana / frecuencia | Severidad |
|---|---|---|---|---|
| 5xx | `requests \| where url !contains "/health" \| summarize total = count(), failed = countif(toint(resultCode) >= 500) \| where failed >= 5 and failed * 100.0 / total > 2` | 5 o más **y** más del 2 % | 5 min / cada 5 min | 1 (error) |
| Latencia alta | `requests \| where url !contains "/health" \| summarize p95 = percentile(duration, 95) \| where p95 > 1000` | p95 por encima de 1 000 ms | 10 min / cada 5 min | 2 (aviso) |

Destino: un grupo de acciones con el correo único del proyecto (constitución §9). La dirección no se escribe en el repositorio.

**Costo y cuota:** con `SamplingRatio = 1` y `TracesPerSecond = null` no hay muestreo ni límite por segundo, así que el **único límite del gasto es el tope diario (daily cap) del recurso**, que fija el líder al crearlo (decisión P7; cuota gratuita de 5 GB al mes, ADR-006). Se recomienda activar al crear el recurso el aviso de Azure al llegar al tope diario (lo decide el líder). Esta tarea no define una regla de alerta de cuota propia (P3 solo pide 5xx y latencia); al llegar al tope, Application Insights deja de ingerir hasta el día siguiente.

## Verificación manual (casos 15 y 16)

Las hace el líder con el recurso creado. La evidencia (capturas y consulta KQL, nunca la cadena de conexión) va en el PR.

**Caso 15 (V1, lado API).**
1. En la terminal, sin escribirla en ningún archivo: `export APPLICATIONINSIGHTS_CONNECTION_STRING='<cadena del recurso>'`.
2. Arrancar la API (`dotnet run --project src/Knock.Api`) con MongoDB detenido, o con `ConnectionStrings__KnockMongo` apuntando a un destino que no responde (decisión P5: sin endpoint de prueba).
3. `curl -i -H 'X-Correlation-Id: obs-v1-<fecha>' http://localhost:<puerto>/api/v1/oficios`. Debe responder 500 y anotar el `traceId` del cuerpo.
4. Esperar de 2 a 5 minutos y buscar en Application Insights con las dos consultas de arriba. Deben aparecer la petición fallida, su excepción y su log, sin query ni datos personales.

**Caso 16 (V2).** Con la API como en el paso 2, repetir la petición del paso 3 más de 5 veces en menos de 5 minutos (y más del 2 % del tráfico de esa ventana). La alerta de 5xx debe dispararse y llegar al correo del grupo de acciones. La de latencia se revisa en el portal (regla creada y su consulta).

## Bandeja de salida y tareas programadas (spec 054, T-07)

Identidad (`knock-api`) y Mercado (`knock-market`) publican el medidor `Knock.Procesos` (`Knock.Hosting.Procesos`). Mensajería no tiene bandeja ni ejecutor propios, así que no lo publica.

| Instrumento | Cuándo suma | Atributos |
|---|---|---|
| `knock.procesos.intentos` | Una vez por cada intento de entrega o de ejecución | `proceso` (`outbox` o `tareas_programadas`), `tipo`, `id`, `intento`, `resultado` (`entregado`, `hecha`, `reintento`, `fallido`, `fallida`, `reserva_perdida`) |
| `knock.procesos.alertas` | En cada evaluación, por cada evento o tarea en alerta | Los mismos, con `resultado` = `fallido`, `fallida` o `atrasado` |
| `knock.procesos.sin_destino` | Una vez al escribir un evento en el estado `sin_destino` (enmienda 2026-11-29) | Solo `proceso` (`outbox`) y `tipo`; nunca el identificador, la carga ni datos personales. No tiene alerta: sirve para ver el volumen |

- **Estado `sin_destino` (spec 054, enmienda 2026-11-29):** estado terminal de `outbox` para los tipos que ninguna entrega atiende (`TiposSinDestino`; lista en `docs/events.md`). Se escribe así desde el principio, con `limpiarEn` a 14 días y sin `programadaPara`: no se reserva, no se reintenta, no suma en `knock.procesos.intentos` y no es un fallo.
- **Qué está en alerta:** lo `fallido`/`fallida`, y lo `pendiente` o `en_proceso` cuya `programadaPara` (o `creadoEn`, si el mensaje no la tiene) pasó hace más de 10 minutos. No entra lo `sin_destino`, así que ya no alertan los tipos sin destino: en Mercado `SolicitudCreada`, `CotizacionRechazada`, `CotizacionRetirada`, `VisitaConfirmada`, `VisitaEnCurso`, `VisitaBloqueada`, `VisitaCerrada`, `AvisoConfianzaPreparado`, `PermisoFotosCambiado`, `OpinionCreada`, `OpinionRespondida` y `PeriodoDeOpinionCerrado`; en Identidad `VerificacionSinRevisarAlertada` y `FotosDeVerificacionBorradas` (antes terminaban `fallido`). Un tipo que no esté ni en la lista de entregas ni en la de sin destino sigue quedando `pendiente` y a los 10 minutos alerta: es la red de seguridad.
- **Cada cuánto:** `TareasProgramadas:IntervaloSegundos` (15 por omisión), en un proceso de fondo aparte. Cada evaluación lee como máximo 100 documentos por colección y por motivo.
- **Registros:** cada intento en `Information` («Background attempt»); cada alerta en `Error` («process_alert») una vez mientras siga en alerta, por réplica.
- **Sin datos personales:** nunca la carga, `datos` ni la clave de negocio. Varios `_id` de la bandeja llevan el `sub`, el `sid` o el id de la persona, así que el `id` publicado (métricas, intentos, alertas y fallos de la bandeja) es el `_id` solo si es un ObjectId; en otro caso son los primeros 32 hexadecimales de su SHA-256.
- **Buscar el documento:** calcular ese resumen sobre los `_id` de la colección (`printf '%s' "<_id>" | sha256sum | cut -c1-32`). Quien ya conozca el `_id` puede relacionarlo: es un seudónimo, no un dato anónimo.
- **Salud:** `/health/ready` no cambia: una cola atrasada no saca al servicio del balanceo (R-14).
- **Pendiente:** la regla de alerta en Azure (Terraform) sobre `knock.procesos.alertas` mayor que cero, o sobre `process_alert` en los registros, todavía no existe. Hasta entonces no se avisa a nadie.

```kusto
traces
| where message startswith "process_alert:"
| order by timestamp desc
```

## Reparto entre réplicas (spec 034, R-06)

Con dos réplicas por componente, `tests/perf/spec034-deploy-sin-corte.js` marca cada petición con `X-Correlation-Id = <RUN_ID>-<vu>-<iteración>` (`RUN_ID` se fija con la variable `RUN_ID`). Después se cuentan las instancias distintas por componente; deben ser 2 en cada uno:

```kusto
// <RUN_ID> es el prefijo del correlation id de la corrida
requests
| where tostring(customDimensions["knock.correlation_id"]) startswith "<RUN_ID>"
| summarize instancias = dcount(cloud_RoleInstance) by cloud_RoleName
```

Ninguna respuesta incluye el nombre de la réplica ni del contenedor: el conteo se hace solo en Application Insights.
