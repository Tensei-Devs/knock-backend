# KNOCK-288 · Límite por IP verificado tras el despliegue

## Qué cambió
- Evaluación, brechas, matriz y hoja de cierre actualizadas: #546 desplegado (`dc973565`), Terraform aplicado y límite medido; rulesets de vuelta al cerrar.

## Por qué
- Los documentos describían el arreglo como pendiente de firma y despliegue.

## A evitar
- `ci-pr` de `main` falló una vez en ZAP por «PII Disclosure» sobre una respuesta 401: el identificador aleatorio puede parecer un número de tarjeta. Se reintentó el trabajo y pasó; no se agregó excepción.
- `proteger-main` exige una aprobación: con los rulesets activos, quien abre el PR no puede fusionarlo sin otra persona.
