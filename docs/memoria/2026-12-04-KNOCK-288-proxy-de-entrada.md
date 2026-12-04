# KNOCK-288 · El límite por IP no veía la dirección del cliente

## Qué cambió
- Spec 035 (enmienda del 2026-12-04): se aceptan redes de confianza dentro de `100.64.0.0/10`; `ForwardedHeaders:ForwardLimit` admite 1 o 2.
- Terraform pasa la red del proxy de entrada de Container Apps (`container_apps_ingress_cidr`) a los cuatro componentes y `ForwardLimit = 2` a Identity, Messaging y Mercado.

## Por qué
- En dev pasaban 19 intentos a `/auth` con un límite de 10: el proxy de entrada se conecta desde `100.100.0.0/16`, que no era de confianza, así que el límite se repartía entre las direcciones del proxy.
- Con la red agregada a mano en el gateway pasaron exactamente 10, también con un `X-Forwarded-For` falso. Los servicios registraban «Unknown proxy» desde la misma red.

## A evitar
- No dar por bueno el límite por IP solo con pruebas locales: contar en el ambiente desplegado cuántas peticiones pasan antes del 429.
- `terraform test` de `deploy/apps` se corre sin `-var-file` para las pruebas sueltas o con `envs/evaluacion.tfvars` y las tres variables del encabezado de `replicas.tftest.hcl`.
