# Endurecimiento de Terraform propuesto por SonarCloud (KNOCK-297)

## Qué cambió
`public_network_access_enabled` de Content Safety y Azure OpenAI por la variable `cognitive_public_network_access` (false por omisión); `identity` administrada en el registro y las dos cuentas de almacenamiento; `client_certificate_mode = "ignore"` en la entrada HTTP de las Container Apps; protección contra purga del Key Vault por la variable `key_vault_purge_protection` (false por omisión). Sin `apply`.

## Por qué
SonarCloud: `terraform:S6329`, `S6378`, `S6382`, `S8847`.

## A evitar
No fusionar ni aplicar sin decisión del Tech Lead: sin Private Endpoint, el acceso público en false deja a Market sin Content Safety ni OpenAI si se encienden. No poner la protección contra purga sin aceptar que es irreversible. No desactivar el acceso público de un registro Basic: Azure solo lo permite en Premium.
