# KNOCK-99 · Texto de la conversación y fotos para el asistente

## Qué cambió

- Mensajería expone `GET /api/v1/interno/conversaciones/{conversacionId}/texto` (enmienda 2026-11-30 de la spec 052, firmada): solo con la credencial de Mercado, solo para el técnico de una conversación abierta y sin bloqueo, con el texto limpio y como máximo 4 000 caracteres.
- Mercado tiene los adaptadores reales de conversaciones y de fotos (`IMediaApi`, spec 024 R-04), solo con `Asistente:Habilitado`.
- Sin cambios de infraestructura: se reutiliza `avisos-key-market`, que ambos servicios ya reciben.

## Por qué

- El resumen y el borrador respondían 503 con el asistente encendido, y un turno con foto siempre caía en la plantilla.

## Decidido

- La decisión (b) de la enmienda habla de «solo lectura» y a la vez deja fuera las cerradas y bloqueadas; los datos solo distinguen `abierta` y `cerrada`, así que solo `abierta` entrega texto (falla cerrado).

## A evitar

- Recortar el texto por el final: el cliente de IA corta lo que pasa de 4 000 caracteres desde el final, así que quien arma la conversación quita primero lo más antiguo.
- Dar por oculto un nombre propio escrito dentro de un mensaje: el filtro de datos personales no los reconoce (spec 024 §15).
