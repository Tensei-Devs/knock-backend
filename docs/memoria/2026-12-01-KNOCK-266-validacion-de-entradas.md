# Validación de entradas: revisión común y topes de transporte (KNOCK-266)

## Qué cambió
`InputGuard` (Knock.Hosting) e `InputGuardFilter` (Knock.Hosting.Mvc), registrado antes del filtro de validación en Identidad, Mercado y Mensajería: 422 por caracteres de control, claves con `$` o `.`, más de 1000 elementos o más de 8 niveles; la clave de `errors` es la del campo, como en los validadores. Las credenciales opacas (`[OpaqueCredential]`) no se inspeccionan. Kestrel limita el cuerpo a 64 KiB, las cabeceras a 16 KiB y la línea a 4 KiB (`ApplyKnockLimits`). `ModelStateProblems` pasó a Knock.Hosting.Mvc, Mercado y Mensajería sanean el 400 y `calleNumero` tiene un máximo de 141. En la spec 009, la nota «validación de entradas» ya está firmada y la de «credenciales opacas» queda sin firma.

## Por qué
La validación por campo no revisaba en todos los casos los caracteres de control ni las claves tipo operador, y faltaban topes de transporte. Las credenciales quedan fuera porque las specs 015, 016 y 033 piden una respuesta de rechazo uniforme: un 422 propio distinguiría causas.

## A evitar
Nombrar los campos de `errors` con el nombre del parámetro de la acción (`request.nombre`). Agregar un filtro global sin revisar los endpoints de autenticación (las pruebas de seguridad que usan Testcontainers solo corren en CI). Probar «no repite el valor» con una cadena corta: usar un valor largo y único.
