# KNOCK-266 · La prueba de CA-052-37 inspecciona la salida real de Serilog

## Qué cambió

- `Registros_Sin_Datos_Personales_CA_052_37` captura la consola (el sink JSON de Serilog) en lugar de un `ILoggerProvider`.
- Envía teléfono, correo, dirección, coordenadas, nombre y texto libre ficticios por las rutas del asistente (éxito, 400, 413, 422 y 503) y revisa que no salgan en los registros ni en las respuestas de error.
- Antes de comprobar la ausencia exige un registro de petición por cada llamada, así una captura vacía hace fallar la prueba.
- `DobleConversaciones` acepta la transcripción como parámetro. No cambia código de producción.

## Por qué

- La prueba pasaba sin mirar nada: `AddKnockLogging` usa `AddSerilog`, que reemplaza la fábrica de registros, y el proveedor añadido no recibía ningún evento. Con una fuga inyectada seguía en verde.

## A evitar

- Añadir un `ILoggerProvider` a un host que usa `AddKnockLogging` para comprobar registros: usar `ConsoleCapture` y exigir que la salida tenga algo. Quedan así `CA_029_15` (`Spec029ConcurrenciaTests`), `Post_NeverWritesTheTextOrThePeopleToTheLogs_CA_053_REPORTE_NO_TERMINADO`, el conteo del evento 247 de `Spec006ScalingTests` y el diagnóstico de `CA_046_69`.
- Tener dos hosts vivos al capturar la consola: `AddSerilog` fija el logger estático y los registros que se crean durante una petición salen con el nivel del último host. Con tres hosts a la vez, una fuga en Debug no se veía.
- Buscar datos con acentos en el registro JSON: se escriben escapados (`\u00ED`).
- Suponer que en Debug tampoco salen datos: el enrutador de ASP.NET escribe la ruta tal como llega. Si alguien pone texto personal en el segmento `{solicitudId}`, el nombre y la dirección quedan en el registro (la redacción solo oculta teléfono, correo y coordenadas). La prueba revisa ese caso con el nivel de producción (Information).

## Verificación

- Las 23 pruebas de `Spec052HttpTests` pasan; no usan contenedores.
- La prueba nueva falla con tres fugas inyectadas a propósito (mensaje en Information, bitácora en Debug y valor repetido en una respuesta 422). La anterior pasaba con la primera. El código se restauró.
