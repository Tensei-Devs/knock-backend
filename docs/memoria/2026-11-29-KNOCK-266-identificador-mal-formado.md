# KNOCK-266 · Enmienda 002: identificador o cursor mal formado (400 o 422)

## Qué cambió

- Nota de enmienda **sin firma** en la spec 002 que reescribe R-10 y CA-06: el cuerpo ilegible responde 400; un identificador de ruta o un cursor mal formados responden lo que fije la spec del endpoint (400, o 422 con `errors.<campo>`).

## Por qué

- La 002 pedía 400 y las specs 040, 046 y 048 piden 422, que es lo que hace el código. La propuesta describe el comportamiento actual sin cambiar contratos.

## A evitar

- Cambiar el código de una ruta publicada para «unificar»: rompe pruebas, contrato y app.
- Dar la regla por vigente antes de la firma.
