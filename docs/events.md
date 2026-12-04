# Eventos de Knock

## Eventos sin destino (spec 054, enmienda 2026-11-29)

Un evento de un tipo que ninguna entrega de la bandeja atiende se escribe **ya** en el estado terminal `sin_destino`, en la misma transacción que el cambio de negocio y con el mismo `_id`: `intentos = 0`, `actualizadoEn` y `limpiarEn = creadoEn + 14 días`, sin `programadaPara` ni `reservadaHasta`. La reserva y el despachador nunca lo toman, no se reintenta, no es un fallo y no entra en las alertas de R-13; lo borra el índice TTL sobre `limpiarEn` de `db/054`. Cada escritura suma 1 en `knock.procesos.sin_destino` (atributos `proceso` y `tipo`). La lista es cerrada por servicio (`TiposSinDestino` en el código): un tipo está en ella o tiene entrega registrada, nunca en las dos, y no se agrega por configuración. Un tipo que no esté en ninguna de las dos sigue quedando `pendiente` y alertando. Cuando una spec defina el consumo de uno de estos tipos, esa spec lo quita de la lista y registra su entrega.

| Servicio | Tipos sin destino |
|---|---|
| Mercado | `SolicitudCreada`, `CotizacionRechazada`, `CotizacionRetirada`, `VisitaConfirmada`, `VisitaEnCurso`, `VisitaCerrada`, `AvisoConfianzaPreparado`, `OpinionRespondida`, `PeriodoDeOpinionCerrado` |
| Identidad | `VerificacionSinRevisarAlertada`, `FotosDeVerificacionBorradas` (registro de auditoría) |

Lo acumulado antes del cambio (estos tipos en `pendiente` o `en_proceso` en Mercado, o también `fallido` en Identidad, y los `CotizacionEnviada` antiguos con `_id` ObjectId) lo mueve una sola vez `db/054-z-outbox-sin-destino.js`: deja `estadoAnterior`, `limpiarEn = ahora + 14 días` y `actualizadoEn`, quita la reserva y no toca `intentos` ni `datos`. Sin `KNOCK_CONFIRMAR=si` solo cuenta por servicio y tipo; ejecutarlo contra la base real requiere la confirmación expresa del responsable del proyecto.

## CotizacionEnviada (spec 020)

Mercado lo inserta en `outbox` dentro de la transacción que guarda la cotización, con la misma forma que los demás eventos (`_id` `CotizacionEnviada:{cotizacionId}`, `datos` `solicitudId` y `cotizacionId`). Se entrega como el aviso `cotizacion_nueva` al cliente. Los documentos escritos antes de este cambio (`_id` ObjectId y sin `datos`) no se reservan; la limpieza única `db/054-z-outbox-sin-destino.js` los pasa a `sin_destino` (sección de abajo). `CotizacionEnviada` no es un tipo sin destino.

## Eventos de Mercado en el buzón de salida (specs 020, 021 y 022)

Mercado escribe cada evento en `outbox` en la misma transacción que el cambio de negocio, con `_id` determinista `{tipo}:{agregadoId}` (un reintento no lo duplica), `estado = pendiente` y `datos` con solo identificadores y datos no personales: nunca descripción, dirección, código, nombre ni teléfono. Insertar el documento no demuestra la entrega: el despachador de Mercado (spec 054, apagado sin `Bandeja:Habilitada`) solo toma los tipos con entrega registrada; los tipos sin destino (sección de arriba) se escriben ya `sin_destino`, y un tipo que no esté en ninguna de las dos listas queda `pendiente` y alerta. Tienen entrega `CambioDeOficio`, `CotizacionElegida`, `OpinionCreada`, `OpinionConsultada`, `OpinionModerada`, `ReporteNoTerminadoCreado`, `TecnicoNoSePresento`, `visita_afectada` y los eventos de las tres tablas de avisos de abajo.

**Hechos que se repiten sobre la misma visita (spec 054, R-02):** su `_id` es `{tipo}:{visitaId}:{version}` y `agregadoId` sigue siendo la visita. En `ReprogramacionPropuesta`, `VisitaReprogramada`, `ReprogramacionRechazada` y `ReprogramacionVencida` (spec 050, R-25; `datos` como los de `VisitaEnCurso`) la versión es el número de la propuesta (`propuestas` en la visita), y la tarea `VencerPropuestaDeReprogramacion` usa `claveNegocio = {visitaId}:{n}`. En `VisitaCerrada` es 1, o 2 si la visita ya se había cerrado al bloquearse. `VisitaCerrada` es sin destino (no tiene entrega registrada); los cuatro de reprogramación sí (tabla de avisos de la visita). `ReprogramacionPropuesta`, `ReprogramacionRechazada` y `ReprogramacionVencida` agregan a `datos` `propuestaPor` (`cliente` o `tecnico`). Los documentos anteriores conservan su `_id` y no se reescriben.

**Avisos de solicitudes (spec 037, R-11):** cada uno va a `POST /api/v1/interno/avisos` de Mensajería con `eventoId` = `_id` del mensaje, una petición por persona, y solo identificadores. En esta tabla la persona y la visita se leen de Mercado al entregar; la forma de los eventos no cambia.

| Evento | Aviso | Recibe (`rol`) | `recurso` |
|---|---|---|---|
| `SolicitudEnviadaATecnico` | `solicitud_nueva` | el técnico del envío (`tecnico`) | solicitud |
| `SolicitudSinTecnicos` | `solicitud_sin_tecnicos` | la persona dueña (`cliente`) | solicitud |
| `CotizacionEnviada` | `cotizacion_nueva` | la persona dueña (`cliente`) | solicitud |
| `CotizacionAceptada` | `cotizacion_aceptada` | el técnico elegido (`tecnico`) | visita |
| `SolicitudCancelada` | `solicitud_cancelada` | cada técnico de `tecnicosAvisar` (`tecnico`) | solicitud |
| `SolicitudVencida` | `solicitud_vencida` | la persona dueña (`cliente`) | solicitud |

| `SolicitudVencida` | `cotizacion_vencida` | cada técnico de `tecnicosAvisar` (`tecnico`) | solicitud |

**Avisos de la visita (spec 054, enmienda del 2026-11-27):** `recurso` = `visitaId`, categoría `visitas`. Las personas salen de `datos`; quién canceló se lee de la visita (`cancelacion.por`).

| Evento | Aviso | Recibe |
|---|---|---|
| `ReprogramacionPropuesta` | `reprogramacion_propuesta` | la parte que no propuso |
| `VisitaReprogramada` | `visita_reprogramada` | las dos partes |
| `ReprogramacionRechazada`, `ReprogramacionVencida` | `reprogramacion_sin_cambio` | quien propuso |
| `CancelacionTardia` | `visita_cancelada` | la parte que no canceló |
| `ClienteAusente` | `cliente_ausente` | la persona cliente |
| `VisitaTerminada` | `visita_terminada` | la persona cliente |

`ClienteAusente` es un evento nuevo (`_id` `ClienteAusente:{visitaId}`; `datos` `visitaId`, `solicitudId`, `clienteId`, `tecnicoUsuarioId`) que se escribe en la misma transacción que marca la ausencia, además de `VisitaCerrada`. Sin aviso por decisión de la enmienda: cancelación con más de 24 horas, `CotizacionRechazada`, `CotizacionRetirada`, `VisitaConfirmada`, `VisitaEnCurso` y `AvisoConfianzaPreparado` (`PermisoFotosCambiado` tiene entrega desde la enmienda del 2026-12-03 de la spec 050; `OpinionCreada` dejó de estar aquí con la enmienda del 2026-12-01 de la spec 051). Un evento de reprogramación anterior sin `propuestaPor` no se migra: queda `fallido` (`VisitaReprogramada` no lo necesita).

**Avisos de cotización final y de ajuste de precio (spec 049, enmienda del 2026-11-27):** `recurso` = `visitaId`, categoría `visitas`; sin precios, motivos ni descripciones. Los eventos no cambian de forma; en `AjustePrecioDecidido` y `AjustePrecioVencido` el técnico se lee de la visita.

| Evento | Aviso | Recibe (`rol`) |
|---|---|---|
| `CotizacionFinalEnviada` | `cotizacion_final_nueva` | la persona cliente (`cliente`) |
| `CotizacionFinalDecidida`, `CotizacionFinalVencida` | `cotizacion_final_respondida` | el técnico (`tecnico`) |
| `AjustePrecioPropuesto` | `ajuste_precio_nuevo` | la persona cliente (`cliente`) |
| `AjustePrecioDecidido`, `AjustePrecioVencido` | `ajuste_precio_respondido` | el técnico (`tecnico`) |

Si falta el destinatario o el recurso de una persona, se avisa a las demás y el mensaje queda `fallido`. Al encender la bandeja se entregan los eventos que sigan `pendiente`, sin filtro por antigüedad; no se reenvía `cotizacion_vencida` de los vencimientos que ya quedaron `entregado`.

**Eliminación con confirmación por servicio (spec 039, ELI-01 a ELI-04; spec 054, TAR-01 y TAR-02):** `CuentaEliminada` (carga `sub`) se escribe ahora para **Mercado** (`_id` `CuentaEliminada:{sub}:{n}`) y para **Mensajería** (`_id` `CuentaEliminada:{sub}-messaging:{n}`, `POST /api/v1/interno/cuentas/{usuarioId}/eliminada`, permiso `cuenta-eliminada`); cada reenvío de `VerificarEliminaciones` es otro número `n`. Mensajería cierra las conversaciones de la persona (`personaEliminada`, 409 `conversation_closed`) y avisa a la contraparte. La tarea `VerificarEliminaciones` (cada 15 minutos) consulta `GET .../eliminacion/verificacion` de cada servicio y reenvía solo a los pendientes, sin límite de intentos.

**Avisos de texto fijo a la contraparte (ELI-04, PRO-D01):** Mercado escribe `AvisoNoDisponible` (`_id` `NoDisponible:{resumen}`, un resumen opaco de la pareja de personas que también usa Mensajería; `datos` `destinatarioId`, `rol`, `aviso`, `recurso`) que se entrega como `cuenta_no_disponible` o `tecnico_no_disponible` a `POST /api/v1/interno/avisos`. `TecnicoEliminado` (carga `usuarioId`) se entrega a Identidad (`POST /api/v1/interno/tecnicos-eliminados`, `esTecnico = false`) y a Mensajería (`POST /api/v1/interno/tecnicos/{usuarioId}/eliminado`); no toca sesiones ni Firebase.

**Recordatorios de visita (spec 050, REC-01; spec 054, TAR-03):** al confirmarse o reprogramarse una visita, la tarea `RecordarVisita` (clave `{visitaId}:{fechaHora}:{horas}`) se programa 24 horas y 1 hora antes; al correr emite `VisitaRecordatorio` (`_id` `VisitaRecordatorio:{clave}`, `datos` ids y `horas`) solo si la visita sigue `confirmada` con esa fecha y hora. Se entrega como `visita_recordatorio` a las dos partes (el cuerpo lleva `horas`).

**Avisos nuevos del catálogo (spec 037, enmienda del 2026-12-01, PRE-02):** `cuenta_no_disponible` (categoría `sistema`, `rol` el de quien lo recibe; «Esta cuenta ya no está disponible»), `tecnico_no_disponible` (categoría `sistema`, `rol` `cliente`; «El técnico ya no está disponible») y `visita_recordatorio` (categoría `visitas`, ambos roles; el cuerpo lleva `horas` 24 o 1: «Tienes una visita mañana» o «Tu visita es en una hora»). Las preferencias de la categoría se consultan antes del push (PRE-01): con la categoría apagada el aviso se guarda y no hay push; `seguridad` y `sistema` no se apagan.

**Limpieza (spec 054, R-11):** al quedar `entregado` o `hecha`, Mercado escribe `limpiarEn` a 14 días; al quedar `fallido` o `fallida`, a 90. Lo borra el índice TTL de `db/054`. Los documentos que ya estaban en un estado terminal sin ese campo no se rellenan.

| Evento | Spec | Cuándo | `datos` |
|---|---|---|---|
| `SolicitudCreada` (sin destino) | 020 | Al crear la solicitud | `solicitudId`, `oficioClave`, `coloniaId`, `venceEn` |
| `CotizacionAceptada` | 021 | Al elegir, para la cotización elegida | `cotizacionId`, `solicitudId`, `tecnicoUsuarioId` |
| `CotizacionRechazada` (sin destino) | 021 | Al elegir, una por cada cotización no elegida | `cotizacionId`, `solicitudId`, `tecnicoUsuarioId`, `motivo` (`other_quote_chosen`) |
| `VisitaConfirmada` (sin destino) | 021 | Al elegir, para la visita creada | `visitaId`, `solicitudId`, `cotizacionId`, `clienteId`, `tecnicoUsuarioId`, `modalidad`, `dia`, `hora` |
| `VisitaEnCurso` (sin destino) | 022 | Al confirmar la llegada con el código correcto | `visitaId`, `solicitudId`, `clienteId`, `tecnicoUsuarioId` |
| `VisitaBloqueada` | 022 | Al tercer intento fallido; una sola vez por visita | `visitaId`, `solicitudId`, `clienteId`, `tecnicoUsuarioId`. Entrega (enmienda 2026-12-03 de la spec 022): `POST /api/v1/interno/reportes-visita-bloqueada` de Identidad (permiso `visita-bloqueada`; reporte de gravedad alta, uno por visita) y después `POST /api/v1/interno/avisos` de Mensajería (tipo `visita_bloqueada`, categoría `seguridad`, al cliente) |
| `VisitaCerrada` (sin destino) | 022 | Al pasar la visita a `cancelada`, `terminada`, `no_presentado` o bloqueada | `visitaId`, `motivo` (`cancelada`, `terminada`, `no_presentado`, `bloqueada`); `_id` versionado (arriba): una visita bloqueada que después se cancela o queda `no_presentado` escribe dos |
| `TecnicoNoSePresento` | 064 | Cuando el cliente dueño reporta que el técnico no llegó (visita `confirmada`, de 15 minutos a 2 horas después de la cita) y la visita pasa a `no_presentado` con `quienFalto = tecnico`; una sola vez por visita (`_id` `TecnicoNoSePresento:{visitaId}`). Entrega: `POST /api/v1/interno/avisos` de Mensajería (permiso `tecnico_no_se_presento`, `rol` `tecnico`, `recurso` = `visitaId`): aviso de texto fijo al técnico («El cliente reportó que no llegaste a tu visita. Si crees que es un error, contacta a soporte.»), sin nombre ni datos del cliente ni de la visita, sin penalización; idempotente por `eventoId`. | `visitaId`, `solicitudId`, `clienteId`, `tecnicoUsuarioId` |
| `AvisoConfianzaPreparado` (sin destino) | 022 | Cada vez que el cliente prepara el aviso (`_id` `{visitaId}:{n}`) | `visitaId`, `solicitudId`, `clienteId`, `tecnicoUsuarioId` |
| `SolicitudEnviadaATecnico` | 028 | Por cada envío de una oleada | `solicitudId`, `tecnicoId`, `oleada` |
| `SolicitudSinTecnicos` | 028 | Al completar la última oleada sin envíos anteriores | `solicitudId` |
| `SolicitudCancelada` | 029 | Al cancelar la solicitud el dueño (una sola vez; la repetición no escribe otro) | `solicitudId`, `tecnicosAvisar` (técnicos con cotización `enviada`) |
| `SolicitudVencida` | 029 | Al vencer una solicitud abierta, por la tarea o por el barrido (una sola vez) | `solicitudId`, `clienteId`, `tecnicosAvisar` |

## Tareas programadas de reparto (spec 028)

Estas tareas viven en `tareas_programadas` de Mercado; no son eventos ni entregan avisos:

| Tipo | Cuándo se programa | Efecto |
|---|---|---|
| `RepartirOleada` | Al crear la solicitud se programa la oleada 1; una revisión puede programar la siguiente. | Avanza la oleada de una solicitud abierta y no vencida, crea los envíos y sus eventos, y programa `RevisarOleada` en la misma transacción. En la última oleada, si ninguna tuvo envíos, escribe `SolicitudSinTecnicos`. |
| `RevisarOleada` | Al repartir, para `ahora + Oleadas:MinutosRevision` (15 minutos por omisión). | Si la solicitud sigue abierta, hay menos del mínimo de cotizaciones activas y no se alcanzó el máximo de oleadas, programa `RepartirOleada` para la siguiente. |

Cada tarea usa `claveNegocio = {solicitudId}:{oleada}`, `programadaPara` en UTC, `estado`, `intentos`, `creadoEn` y `actualizadoEn`. La reserva agrega `reservadaHasta` y `reservaId`; su confirmación transaccional incrementa `confirmacionesReserva`. Los estados son `pendiente`, `en_proceso`, `hecha` y `fallida`. El índice único por `tipo` y `claveNegocio`, la confirmación de la reserva y el avance condicionado protegen los efectos frente a reintentos y retomas; una reserva vencida no garantiza que solo haya un manejador físicamente en ejecución.

La tarea `VencerSolicitud` (clave de negocio `{solicitudId}`) la programa la creación de la solicitud para su `venceEn`, y la recurrente `BarrerVencidas` (spec 029, clave `recurrente:{segundos}`, cada `Solicitudes:MinutosBarrido` minutos, lotes de 100) respalda las que no se vencieron. Ambas usan la misma actualización condicionada, así que una solicitud vence una sola vez aunque corran dos réplicas. Los identificadores de eventos y tareas deben tratarse como datos sensibles al correlacionarlos: no incluir descripción, dirección, nombres, teléfonos ni `sub` en sus ejemplos o registros de reparto.

## Eventos de la purga de fotos de verificación (spec 057)
Buzón de Identidad, `_id` determinista `{tipo}:{verificacionId}:1`, carga solo con identificadores. Los dos son **sin destino** (spec 054, enmienda 2026-11-29): quedan como registro de auditoría, se escriben ya `sin_destino` y nunca terminan `fallido`. `AvisarAlVerificador` sigue marcando `alertadaEn` una sola vez sobre la verificación (esa marca impide repetirla); el evento no genera ninguna alerta ni aviso.

| Evento | Destino | Carga | Productor | Entrega |
|---|---|---|---|---|
| `VerificacionSinRevisarAlertada` | identity | `verificacionId`, `enviadoEn` | tarea `AvisarAlVerificador` (24 h) | sin destino |
| `FotosDeVerificacionBorradas` | messaging | `verificacionId`, `usuarioId`, `razon` (`decidida`, `vencida`, `baja_de_cuenta`) | `PurgaDeVerificacion` | sin destino |

## Evento de Mensajería en el buzón de salida (spec 030)

Mensajería inserta `MensajeNuevo` en `outbox` dentro de la misma transacción que guarda el mensaje y actualiza los contadores (`_id` determinista `MensajeNuevo:{mensajeId}`, `estado = pendiente`, `intentos = 0`). `agregadoId` es el `conversacionId`. Nunca lleva el texto del mensaje, nombres, teléfonos ni direcciones.

| Evento | Spec | Cuándo | `datos` |
|---|---|---|---|
| `MensajeNuevo` | 030 | Al guardar un mensaje enviado en una conversación | `conversacionId`, `destinatarioUsuarioId` |

El despachador de avisos (spec 037) es el único consumidor previsto: deduplica por evento, recurso y persona, y agrupa los `mensaje_nuevo` en una ventana de 5 minutos. Mientras no esté activo (`Notificaciones:PushHabilitado = false`), el documento queda pendiente y no demuestra entrega. El cliente FCM real existe y se enciende con `Notificaciones__PushHabilitado=true` (lee `Notificaciones:Fcm:ProjectId` y el secreto `fcm-service-account`; sin ellos no arranca).

## Eventos de Identidad en el buzón de salida (specs 039, 043, 053, 054 y 059)

Identidad escribe cada evento en su `outbox` con `_id` determinista `{tipo}:{recursoId}:{version}` (`OutboxReglas.BuildId`), un `destino` (`market`, `messaging` o `identity`) y una carga solo de identificadores (`OutboxReglas.Validate` rechaza campos como nombre, teléfono, dirección, texto, correo o CURP). El procesador de la bandeja (spec 054) los entrega por las rutas internas de cada servicio (`docs/endpoints.md`, filas `/api/v1/interno/*`) con un token de servicio de 5 minutos; 202 también si ya los recibió. Los tipos permitidos salen de `OutboxReglas.Tipos`.

| Evento | Spec | Destino | Cuándo | Carga | Consumidor |
|---|---|---|---|---|---|
| `CuentaSuspendida` | 059 | market | Al suspender de forma preventiva la cuenta por un reporte de gravedad alta | `eventoId`, `usuarioId`, `reporteId`, `desde` (`_id` `CuentaSuspendida:{reporteId}:1`) | `POST /api/v1/interno/eventos` de Mercado: el perfil del técnico pasa a `suspendido` y cada cita próxima genera el aviso `visita_afectada` al cliente |
| `CuentaReactivada` | 059 | market | Al levantar la suspensión | `eventoId`, `usuarioId`, `desde` (`_id` `CuentaReactivada:{reporteId}:1`) | `POST /api/v1/interno/eventos` de Mercado: el perfil vuelve a `activo` |
| `CuentaEliminada` | 039 | market | Al vencer el plazo de gracia de la eliminación (tarea `EliminarCuenta`, 7 días) | `sub` (`_id` `CuentaEliminada:{sub}:1`) | `POST /api/v1/interno/cuentas/{usuarioId}/eliminada` de Mercado: cancela visitas confirmadas y anonimiza opiniones |
| `sesion_revocada` | 037 | messaging | Al revocar una sesión (cierre de sesión, cierre remoto, expulsión por el límite de sesiones, reuso del token de renovación, cambio de número, suspensión) | `sid` (`_id` `sesion_revocada:{sid}:1`) | `POST /api/v1/interno/avisos` de Mensajería: borra los dispositivos de esa sesión |
| `exportacion_lista` | 039 | messaging | Al guardar el ZIP de la exportación de datos propios | `eventoId`, `usuarioId` (el `sub`), `recurso` (el id interno); `_id` `exportacion_lista:{usuarioId}-{segundos}:1` | `POST /api/v1/interno/avisos` de Mensajería (spec 037): aviso `exportacion_lista` de texto fijo, categoría `sistema`, sin rol y **sin enlace**; la app pide el enlace de 24 horas con `GET /api/v1/me/exportaciones/ultima` |
| `recuperacion_solicitada` | 039 (enmienda 2026-12-01) | messaging | Al crearse un caso de recuperación de acceso | `eventoId`, `usuarioId` (el `sub` de la cuenta), `recurso` (id del caso); `_id` `recuperacion_solicitada:{casoId}:1`; nunca el número nuevo | `POST /api/v1/interno/avisos` de Mensajería (permiso `recuperacion_solicitada`): aviso de seguridad de texto fijo a la cuenta, en la app y por push; idempotente por `eventoId` |
| `BloqueoCreado` | 043 | market y messaging (un evento por destino) | Al bloquear a una persona | `eventoId`, `bloqueaId`, `bloqueadoId`, `ocurridoEn` (`_id` `BloqueoCreado:{bloqueoId}:{destino}:1`) | `POST /api/v1/interno/bloqueos` de cada servicio: mantiene su proyección `bloqueos` |
| `BloqueoEliminado` | 043 | market y messaging | Al quitar el bloqueo | igual que `BloqueoCreado` | igual; repetirlo no cambia nada |
| `ApelacionResuelta` | 060 | identity | Al resolver desde el panel la apelación de una persona suspendida | `eventoId`, `reporteId`, `decision` (`_id` `ApelacionResuelta:{reporteId}:1`) | Solo auditoría: la entrega interna la da por aceptada sin llamar a ningún servicio; la persona no tiene dispositivos y no recibe push |
| `ReporteDecidido` | 053 | messaging | Al decidir un reporte en el panel; uno por cada parte, sin datos de la otra | `eventoId`, `usuarioId`, `reporteId`, `rol`, `accion` | `POST /api/v1/interno/avisos` de Mensajería (spec 037, CA-20): aviso `reporte_decidido` de texto fijo (categoría `sistema`, sin rol); la entrega manda solo `eventoId`, `tipo`, `destinatarioId` y `recurso` (el reporte), nunca la gravedad, la acción ni el motivo |
| `TecnicoOcultado` | 053 | market | Al decidir con gravedad alta que oculta al técnico | `eventoId`, `usuarioId`, `reporteId` | `POST /api/v1/interno/tecnicos-ocultados` de Mercado: el técnico deja de aparecer en búsqueda y perfil público |

Dónde existe cada uno (revisado contra `sprint-05`): todos los de la tabla tienen su productor en `sprint-05`, y también sus consumidores en Mercado (`/interno/eventos`, `/interno/cuentas/{usuarioId}/eliminada`, `/interno/bloqueos` y `/interno/tecnicos-ocultados`) y en Mensajería (`/interno/avisos` y `/interno/bloqueos`). La entrega de Identidad (`EntregaInternaHttp`) cubre todos menos `TecnicoOcultado`, que en `sprint-05` queda para reintento hasta agotar sus intentos; su entrega llega con el PR #408, aún sin fusionar.

`visita_afectada` es un tipo de aviso (rol `cliente`, recurso de `visitas`) que Mercado escribe en su propia bandeja, uno por cada cita próxima del técnico suspendido, y que su despachador entrega a `POST /api/v1/interno/avisos` de Mensajería (spec 059, R-11).

## Eventos de Mercado: elección, permiso de fotos y reporte (specs 048, 050, 053 y 054)

Mismo formato que los eventos de Mercado de arriba (`_id` `{tipo}:{agregadoId}`, `estado = pendiente`, `datos` solo con identificadores).

| Evento | Spec | Cuándo | `datos` | Consumidor |
|---|---|---|---|---|
| `CotizacionElegida` | 048 | Al elegir la cotización, además de `CotizacionAceptada` y `CotizacionRechazada` | `solicitudId`, `cotizacionId`, `tecnicoUsuarioId` | `POST /api/v1/interno/eventos` de Mensajería (permiso `CotizacionElegida`): cierra las demás conversaciones de la solicitud sin borrar mensajes. El evento, su entrega desde Mercado y el consumidor están en sprint-05 |
| `PermisoFotosCambiado` | 050 | Al cambiar el permiso del cliente de publicar las fotos del trabajo (`PUT /api/v1/visitas/{id}/permiso-fotos`; `_id` `PermisoFotosCambiado:{visitaId}:{ticks}`) | `visitaId`, `solicitudId`, `clienteId`, `tecnicoUsuarioId`, `permiso` | Entrega `EntregaPermisoFotos` (spec 050, enmienda 2026-12-03): publica o retira las fotos según el permiso vigente. |
| `ReporteNoTerminadoCreado` | 050, 053 | Al reportar el cliente que la visita no se terminó (`POST /api/v1/visitas/{id}/no-terminado`) | `visitaId`, `solicitudId`, `clienteId`, `tecnicoUsuarioId`; el texto no viaja | `POST /api/v1/interno/reportes-no-terminados` de Identidad: lee el texto en `GET /api/v1/interno/visitas/{visitaId}/reporte-no-terminado` y abre el reporte en la cola del panel. El evento, su entrega desde Mercado y el consumidor están en sprint-05 |
| `OpinionCreada` | 051 (enmienda 2026-12-01) | Al crear el cliente una opinión (`POST /api/v1/visitas/{id}/opinion`), en la misma transacción; `_id` `OpinionCreada:{opinionId}`. Deja de ser `sin_destino` (AVI-01) | `visitaId`, `tecnicoId`, `tecnicoUsuarioId`; nunca la calificación, el texto, las fotos ni el nombre de quien la escribió | `POST /api/v1/interno/avisos` de Mensajería (permiso `opinion_nueva`, `rol` `tecnico`, `recurso` = `visitaId`): aviso de texto fijo «Recibiste una opinión nueva» al técnico, categoría `visitas`; el cliente no recibe aviso; idempotente por `eventoId`. Un evento anterior sin `tecnicoUsuarioId` se rechaza sin avisar |
| `OpinionConsultada` | 061 (enmienda 2026-12-01) | Cada vez que el panel abre el detalle de una opinión (`GET /api/v1/admin/opiniones/{id}`); `_id` `OpinionConsultada:{opinionId}:{ObjectId}` (un evento por consulta) | `opinionId`, `tecnicoId`, `accion` (`consultada`), `porId`; nunca el texto, la calificación, las fotos ni el motivo | `POST /api/v1/interno/opiniones-moderadas` de Identidad (permiso `opinion-moderada`): auditoría `opinion_consultada`; no avisa a nadie. Idempotente por `eventoId` |
| `OpinionModerada` | 061 | Al ocultar o mostrar una opinión desde el panel (`POST /api/v1/admin/opiniones/{id}/ocultar` o `/mostrar`) y solo si cambió su estado; `_id` `OpinionModerada:{opinionId}:{ticks}` | `opinionId`, `tecnicoId`, `tecnicoUsuarioId`, `accion` (`ocultada` o `mostrada`), `porId`; nunca el texto ni el motivo | `POST /api/v1/interno/opiniones-moderadas` de Identidad (permiso `opinion-moderada`): auditoría `opinion_ocultada` u `opinion_mostrada`; y, solo al ocultar, `POST /api/v1/interno/avisos` de Mensajería (permiso `opinion_oculta`, `rol` `tecnico`): aviso de texto fijo al técnico sin motivo ni datos de la opinión. Se marca entregado cuando todos los destinos responden 202 |
| `CambioDeOficio` | 045 | Al crear o editar un oficio desde el panel (`POST /api/v1/admin/oficios` o `PUT /api/v1/admin/oficios/{clave}`), en la misma transacción que el cambio; `_id` `CambioDeOficio:{ObjectId}` | `oficioClave`, `accion` (`creado` o `editado`), `porId` (el `sub` de la persona del panel); nunca los valores del oficio | `POST /api/v1/interno/cambios-de-oficio` de Identidad (permiso `cambio-de-oficio`): auditoría `oficio_creado` u `oficio_editado` con permiso `catalog:manage`. Se marca entregado cuando Identidad responde 202 |
| `TecnicoRegistrado` | 046 (enmienda propuesta 2026-11-30) | Al registrarse una persona como técnico (`POST /api/v1/tecnicos`) y, por si el primero no llegó a escribirse, al repetir el intento con perfil existente (409); `_id` `TecnicoRegistrado:{sub}` | `usuarioId` (el `sub`); nada más | `POST /api/v1/interno/tecnicos-registrados` de Identidad (permiso `tecnico-registrado`): `usuarios.esTecnico = true`. Las cuentas anteriores se corrigen con `db/relleno/marcar-tecnicos-registrados.js` |

## Tareas programadas de vencimiento (specs 029 y 050)

Viven en `tareas_programadas` de Mercado (mismo formato que las de reparto de arriba):

| Tipo | Cuándo se programa | Efecto |
|---|---|---|
| `VencerSolicitud` (spec 029, R-09) | Al crear la solicitud, para su `venceEn` (el catálogo de Identidad la lista con 48 h) | Vence la solicitud de su clave de negocio; sin efectos si ya tiene cita, está cancelada o ya venció. El manejador está en sprint-05 |
| `CerrarPeriodoDeOpinion` (spec 054) | Al terminar la visita (`POST /api/v1/visitas/{id}/terminar`), 30 días después | Cierra el plazo de opinar; una visita ya calificada lo cierra igual, sin efecto. La programación y el manejador `CerrarPeriodoDeOpinion` están en sprint-05 |
