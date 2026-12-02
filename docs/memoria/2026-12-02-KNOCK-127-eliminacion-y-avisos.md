# KNOCK-127 · Eliminación verificada, persona eliminada, dejar de ser técnico y avisos nuevos (specs 039, 037, 030, 046, 050 y 054)

## Qué cambió

- **Preferencias de avisos (spec 037, PRE-01 a PRE-03).** El despachador consulta `preferencias_avisos` (solo lectura, caché de un minuto por persona) antes del push: con la categoría apagada el aviso se guarda en la bandeja y no sale push; `seguridad` y `sistema` no se apagan. Tipos nuevos `cuenta_no_disponible`, `tecnico_no_disponible` y `visita_recordatorio` (el cuerpo lleva `horas` 24 o 1).
- **Eliminar ahora (spec 039, ELI-01 a ELI-05).** `POST /api/v1/me/eliminacion/inmediata` y la baja de 7 días usan el mismo ejecutor (`AccountErasureService`): la cuenta queda `eliminando` (sin perfil, direcciones ni sesiones, con el celular cifrado todavía), se abre el registro `eliminaciones` con el estado de `identidad`, `mercado` y `mensajeria` y `CuentaEliminada` se entrega a Mercado y a Mensajería. La tarea `VerificarEliminaciones` (cada 15 minutos) consulta la verificación de cada servicio, reenvía solo a lo pendiente sin límite de intentos (espera de 5 s a 1 hora) y deja la cuenta `eliminada` cuando los tres confirman; a las 24 horas deja un registro `Error` sin datos personales.
- **Verificación por servicio.** Mercado y Mensajería exponen `GET /api/v1/interno/cuentas/{usuarioId}/eliminacion/verificacion`; cada `IAccountEraser` de Mercado ganó `HasDataAsync`. Mensajería borra dispositivos, avisos y preferencias de la persona.
- **Persona eliminada (spec 030).** Las conversaciones de la persona quedan `cerrada_por_eliminacion` (409 `conversation_closed`, `personaEliminada: true`, sin su nombre) y la contraparte recibe un aviso de texto fijo; el `eventoId` es un resumen opaco de la pareja (`AvisoNoDisponible.EventId`) para que Mercado y Mensajería no lo dupliquen ni dejen el identificador de la persona eliminada.
- **Dejar de ser técnico (spec 046, PRO-D01 a PRO-D03).** `DELETE /api/v1/tecnicos/me` con confirmación `ELIMINAR`, 3 por hora: retira cotizaciones, cancela visitas confirmadas, anonimiza el perfil, avisa a los clientes y emite `TecnicoEliminado` (Identidad deja `esTecnico = false`; Mensajería cierra las conversaciones como técnico). No toca sesiones ni Firebase.
- **Recordatorios (specs 050 y 054).** `RecordarVisita` se programa al confirmar y al aceptar una reprogramación (24 h y 1 h antes, clave `visitaId:fechaHora:horas`); al correr solo emite si la visita sigue confirmada con esa fecha y hora, así que cancelar, terminar o reprogramar deja sin efecto los pendientes sin tener que borrarlos.
- **Firebase (spec 039, FIR y UID).** Identidad guarda cifrado cada UID de los ID tokens que verifica (`usuarios.firebaseUids`, sin tope duro) y la eliminación borra cada UID antes del celular cifrado, nunca por celular. Cuentas anteriores: búsqueda por celular y borrado solo si `Derive(uid)` coincide con el `sub`, si no `firebase_sin_coincidencia`. Cinco UID es el umbral de poda (solo se descartan los que Firebase confirma que ya no existen), 20 deja el `Warning` `firebase_uids_en_tope`. Sin `Firebase:ServiceAccount` la eliminación completa responde 503 `firebase_unavailable` antes de borrar nada. Terraform: variable `enable_firebase_user_deletion` (apagada) que entrega a Identidad el secreto `fcm-service-account`.

## Por qué

- Hoy la eliminación daba la cuenta por borrada sin saber si Mercado terminó, Mensajería no participaba y un reenvío fallido tras cinco intentos quedaba sin atender; el registro por servicio y la tarea de verificación lo vuelven comprobable.
- Buscar el usuario de Firebase por celular podía borrar a otra persona si el número se reasignó; el UID exacto lo evita y el umbral evita perder identificadores vigentes.
- El estado `eliminando` conserva el celular cifrado solo mientras haga falta el borrado externo.

## A evitar

- Dar la eliminación por completa antes de que cada servicio confirme su verificación; la verificación solo lee y nunca asume que terminó si el servicio no responde.
- Poner el identificador de la persona eliminada en un `eventoId`, un registro o un evento que ve la contraparte.
- Descartar un UID de Firebase por tener cinco o más: solo se descarta el que Firebase confirma que ya no existe.
- Usar `PhoneProtector.Unprotect` fuera del borrado externo de una cuenta que se elimina.

## Decidido

- `eliminando` se aplica también a la baja de 7 días (misma secuencia que la inmediata); sigue siendo la misma gracia y la misma cancelación.
- La repetición de `POST /me/eliminacion/inmediata` con la sesión ya cerrada responde 401 en el borde (la sesión se revocó); el servicio responde 202 `eliminando` si la cuenta ya lo está.

## Verificación

- Build sin advertencias, unitarias, arquitectura y seguridad dirigidas en verde; integración dirigida de recordatorios, dejar de ser técnico, persona eliminada, cuenta en Mercado y despachador en verde; la integración que necesita el emulador de Firebase y el resto de la suite corren en el CI.

## Corrección de la reserva concurrente de avisos

La prueba `Dispatch_DeduplicatesTheSameEventUnderConcurrency_CA_037_03` falló en la corrida `46824129715` de `develop`. DocumentDB abortó una inserción en `notifications.enviados` al adquirir el bloqueo del índice único. La reserva usa el turno por clave existente en cada instancia. Entre réplicas, el índice único sigue decidiendo quién obtiene la reserva y se reintentan únicamente las escrituras abortadas por conflicto o interbloqueo, con un límite de seis intentos.

Stryker agotó los 40 minutos en los PR #514, #516 y #517. Por ejemplo, en #517 un cambio fuera de C# en el proyecto de pruebas amplió la selección a 3 168 mutantes a pesar de `--since`. El job dispone de 120 minutos y conserva su selección y la publicación de resultados.
