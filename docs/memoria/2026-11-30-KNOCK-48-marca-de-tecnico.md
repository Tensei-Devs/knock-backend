# KNOCK-48: Identidad marca esTecnico cuando Mercado registra al técnico

## Qué cambió

Al registrar el perfil, Mercado escribe el evento `TecnicoRegistrado` en su bandeja de salida (solo el `sub`) y lo entrega a `POST /api/v1/interno/tecnicos-registrados` de Identidad, que pone `usuarios.esTecnico = true`. El mismo evento se repite si la persona ya tenía perfil (409). Se agregan el script `db/relleno/marcar-tecnicos-registrados.js` (preparado, sin aplicar) y la enmienda propuesta, sin firmar, de la spec 046 (R-59 a R-61, CA-77 a CA-79).

## Por qué

El recorrido real del 30-nov mostró que la app quitaba la pestaña Trabajo tras el alta: `GET /me` decía `esTecnico: false` porque nada lo ponía en verdadero. También afectaba la suspensión preventiva (spec 059, R-03), que solo suspende cuentas técnicas.

## A evitar

- Escribir en `usuarios` desde Mercado: cada servicio escribe solo en sus colecciones; por eso va por evento.
- Aplicar el script de `db/relleno` sin leer antes la simulación: desde la marca, una decisión crítica del panel sí suspende a esas cuentas.
- El evento se escribe después del perfil y no en la misma transacción (el alta usa su propio reintento por conflictos de escritura); lo cubren repetir el registro y el script.
- La enmienda vale solo cuando una persona la firme.
