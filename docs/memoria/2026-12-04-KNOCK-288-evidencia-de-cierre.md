# KNOCK-288 · Evidencia de cierre del backend

## Qué cambió
- `docs/EVALUACION.md`, brechas, cifras e inventario de endpoints regenerados sobre `d5a34680`; matriz B01–B34 y hoja de cierre de tareas.
- Bug de fiabilidad de SonarCloud en `ArchivosMigrator`: la enumeración de blobs ahora propaga el token de cancelación.

## Por qué
- La evaluación pide respuestas con evidencia y las tarjetas de Jira se cierran después a partir de la hoja.

## A evitar
- Messaging está en 2 réplicas por un cambio a mano: un `terraform apply` sin `-var replicas` lo devuelve a 1.
- Con 2 réplicas y sin sesiones fijas, las apps anteriores a `app-v1.3.0-n4` fallan el chat en vivo.
