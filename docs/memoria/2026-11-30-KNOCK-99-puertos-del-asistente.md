# KNOCK-99 · Referencia de mercado real para el asistente y enmienda del texto de la conversación

## Qué cambió

- `IReferenciaMercado` tiene adaptador real (`AsistenteReferenciaReal`): percentiles 25 a 75 de la spec 048 por el contrato público `IRequestsApi`, solo con `Asistente:Habilitado`. La caché de ASI-04 se invalida al aceptar una cotización.
- Las conversaciones siguen cerradas (503): se propone la enmienda 2026-11-30 de la spec 052, sin firma, con la ruta interna de Mensajería.
- Pendiente aparte: `IAiImageSource` sigue en `UnavailableAiImageSource`, así que un turno con foto responde con la plantilla (`image_rejected`).

## Por qué

- Con el asistente encendido, ASI-02, ASI-03 y ASI-04 respondían 503: dos puertos solo tenían el respaldo que falla cerrado.
- El texto del chat vive en otro servicio y ninguna spec firmada define cómo pedirlo; la ruta no se inventa.

## A evitar

- Dar por conectada una función porque sus pruebas HTTP pasan: aquí pasaban con dobles. Revisar qué implementación registra el módulo con el interruptor encendido.
- Leer la base de otro servicio o reenviar la sesión de la persona hacia una ruta que ninguna spec fija.
