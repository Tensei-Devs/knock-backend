# Borradores de specs 065 a 067: App Check, bloqueo desde el chat y sugerencia de oficio con Azure (KNOCK-266)

## Qué cambió
- Se agregan en estado **Borrador** las specs 065 (App Check solo en observación en la puerta de entrada), 066 (bloquear a la otra parte desde una conversación, sin exponer su identificador) y 067 (sugerir el oficio a partir de la foto de la solicitud con el análisis de imágenes de Azure AI Vision, sin modelo propio).
- La spec 043 (aprobada) recibe una nota de enmienda del 2026-11-28 con su línea de firma **sin marcar**: BLO-03 no lista los bloqueos hechos por conversación, suma `bloqueoId` y la colección `bloqueos` suma `origen` y `etiqueta`.
- Solo documentos: sin código, dependencias, contrato ni infraestructura. No se creó ningún recurso de Azure.

## Por qué
Las tres necesitan una firma antes de programarse. La 065 fija los nombres compartidos con la app (`AppCheck:Modo`, `X-Firebase-AppCheck`, `enable_app_check_observe`). La 066 deja la lista de bloqueos de chat con la etiqueta que el chat ya mostraba y un identificador opaco, para que el técnico nunca vea el nombre del cliente. La 067 cita el texto del profesor, compara los servicios de Azure disponibles y elige uno gratuito y sin entrenamiento; separa lo que es aprendizaje automático (el modelo preentrenado de Azure) de lo que son reglas, y no da por cumplidas HU-060 ni TT-ML-01.

## A evitar
- Programar a partir de un borrador o crear el recurso de Azure sin autorización expresa.
- Presentar la tabla de oficios, la búsqueda por sinónimos o el orden «Recomendadas» como aprendizaje automático.
- Presentar métricas de un conjunto pequeño como prueba de lo que pasará con usuarios reales.
- Rechazar peticiones por App Check sin medir antes y sin otra firma.
- Entregar a la app el identificador o el nombre de la otra persona de una conversación, o mostrar en la lista de bloqueos más de lo que el chat ya mostraba.
