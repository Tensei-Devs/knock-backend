# Sugerencias restantes de SonarCloud en pruebas (KNOCK-297)

## Qué cambió
Propiedades de encabezado en lugar de cadenas (ASP0015) en las pruebas de compresión y de encabezados de seguridad; `[GeneratedRegex]` (SYSLIB1045) en tres clases de prueba.

## Por qué
Eran las sugerencias de Roslyn sin arreglo automático que quedaban abiertas.

## A evitar
`ASP0018` en las rutas comodín de los servidores de prueba se deja: el parámetro no se usa a propósito.

También pruebas de `AccountStore` para casos de recuperación y otras sesiones abiertas (solo CI).
