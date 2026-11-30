# 2026-11-30 · KNOCK-127 · Almacén real de las exportaciones de datos (spec 039, R-22)

## Qué cambió
`AzureExportStorage` guarda el ZIP en el contenedor privado `exportaciones` y firma al consultarlo un enlace de delegación de usuario de solo lectura, de un blob, HTTPS y 24 horas. Se enciende con `Exportaciones:Blob:Habilitado` (apagado por omisión; sigue `UnavailableExportStorage`). En `deploy/apps`, `enable_export_storage` (apagado) agrega las dos variables de Identidad; el contenedor, el borrado a los 7 días y los roles ya existían. Sin dependencias nuevas. Sin aplicar en Azure.

## Por qué
Solo estaba registrado el sustituto que falla cerrado, así que la app no podía ofrecer «descargar mis datos». La enmienda del 2026-11-23 se respeta: el aviso va sin enlace y el enlace sale solo en `GET /me/exportaciones/ultima`.

## A evitar
No usar llaves de la cuenta (están deshabilitadas) ni crear el contenedor desde la aplicación. No pasar el error de Azure como excepción interna: repite la dirección del blob y acaba en los registros. No cachear la llave de delegación con menos vida que el enlace: el SAS deja de valer cuando vence la llave. El SAS dura 24 horas más un minuto de tolerancia de reloj, un minuto por encima de la `sas_policy` de la cuenta (acción por omisión: solo registrar); si esa política pasa a bloquear, hay que ajustarlo. No encender el interruptor sin comprobar una descarga real con una cuenta propia.
