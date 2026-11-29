# Endurecimiento de Terraform propuesto por SonarCloud (KNOCK-297)

## Qué cambió
`public_network_access_enabled` de Content Safety y Azure OpenAI por la variable `cognitive_public_network_access` (true por omisión: sin Private Endpoint, cerrarlo dejaría sin IA a Mercado; EXC-035, vence 2027-01-31); `identity` administrada en el registro y las dos cuentas de almacenamiento; `client_certificate_mode = "ignore"` en la entrada HTTP de las Container Apps; protección contra purga del Key Vault por la variable `key_vault_purge_protection` (false por omisión). Sin `apply`.

## Por qué
SonarCloud: `terraform:S6329`, `S6378`, `S6382`, `S8847`.

## A evitar
No aplicar sin decisión del Tech Lead. No poner el acceso público de los servicios cognitivos en false sin un Private Endpoint: Mercado perdería Content Safety, OpenAI y Vision. No poner la protección contra purga sin aceptar que es irreversible. No desactivar el acceso público de un registro Basic: Azure solo lo permite en Premium.
