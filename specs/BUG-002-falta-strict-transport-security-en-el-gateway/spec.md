# BUG-002 — Falta el encabezado Strict-Transport-Security en el gateway

> **Jira:** KNOCK-239 · **Épica:** EP-13 · **Módulo:** Gateway · **Responsable:** José Guillermo Rangel Hernández · **Sprint:** S4 · **Puntos:** 2 (propuesto) · **Capas:** Back
> **Repositorio:** knock-backend · **Otra parte en:** —
> **Fuentes:** docs/modelo-de-amenazas.md H-01 · docs/security-headers.md · docs/evidencia/KNOCK-78-resumen.md · specs/009
> **Skills:** security-core, foundation-backend
> **Estado:** Aprobada

## 1. Objetivo
Ninguna respuesta del gateway desplegado incluye `Strict-Transport-Security`, aunque `Program.cs` llama a `UseHsts()` fuera de Development. Se comprobó con `curl -D` en `/health`, `/sitemap.xml` y `/api/v1/me/x`. Se diagnostica la causa y se corrige para que las respuestas HTTPS lo incluyan.

## 2. Historia y casos de prueba
**BUG-002** — Como persona que usa la app, quiero que el gateway pida HSTS en toda respuesta HTTPS, para que el navegador no acepte un primer acceso por HTTP.

| Caso | Criterio (Dado / Cuando / Entonces) | Verificación |
|---|---|---|
| TC-BUG-002-01 | Dado una petición que llega al gateway como HTTP interno con `X-Forwarded-Proto: https` de una red de confianza, cuando se responde cualquier ruta (`/health`, anónima, 401, 404, 429) → la respuesta lleva `Strict-Transport-Security: max-age=…; includeSubDomains` | SecurityTest/Gateway/HstsTests.ForwardedHttps_ResponseCarriesHsts_TC_BUG_002_01 |
| TC-BUG-002-02 | Dado el mismo caso sin `X-Forwarded-Proto` o desde una red que no es de confianza → el encabezado **también** se envía (es inofensivo por HTTP, los navegadores lo ignoran) y no se confía en el encabezado para nada más | SecurityTest/Gateway/HstsTests.UntrustedSource_StillCarriesHsts_TC_BUG_002_02 |
| TC-BUG-002-03 | Dado el gateway sin `Security:Hsts` → el encabezado sale con `max-age=31536000; includeSubDomains` (los valores por defecto documentados en `docs/security-headers.md`) y nunca con `preload`; con `Security:Hsts:MaxAge` configurado sale el valor configurado, y un valor ≤ 0 impide arrancar (igual que Identidad y Mercado) | UnitTest/Gateway/HstsOptionsTests.MaxAge_IsConfigurable_TC_BUG_002_03 |
| TC-BUG-002-04 | Dado el entorno Development → no se envía (para no fijar HSTS en `localhost`) | SecurityTest/Gateway/HstsTests.Development_DoesNotSendHsts_TC_BUG_002_04 |
| TC-BUG-002-05 | Dado el gateway desplegado → `curl -D` en `/health`, `/sitemap.xml` y `/api/v1/me/x` muestra el encabezado, y el modelo de amenazas marca H-01 como cerrado | (comando) curl -D contra el gateway tras el despliegue · docs/modelo-de-amenazas.md |

## 3. Alcance / No-alcance
- **In (este repositorio):**
- **Diagnóstico** (antes de escribir el arreglo): reproducir con el host de pruebas por qué falta. Hipótesis: `UseHsts()` solo emite el encabezado cuando `Request.IsHttps` es verdadero y no es `localhost`; detrás del ingreso la petición llega como HTTP y `ForwardedHeaders` solo aplica `X-Forwarded-Proto` si el origen está en `ForwardedHeaders:KnownNetworks` (`deploy/apps/main.tf` lo fija con `var.container_apps_subnet_cidr`); si la IP del proxy del ingreso queda fuera de esa red, el esquema sigue siendo `http` y el encabezado no sale.
- **Corrección propuesta:** fijar `Strict-Transport-Security` en `SecurityHeadersMiddleware` (donde ya se fijan los demás encabezados en `OnStarting`, así vale en 401, 429 y 503) fuera de Development, sin depender del esquema que vea Kestrel; quitar `UseHsts()` para no duplicar.
- `Security:Hsts` en el gateway con los valores por defecto documentados y validación al arrancar.
- Pruebas de seguridad y actualización de `docs/security-headers.md` y del modelo de amenazas.
- **Out:**
- Cambiar la red de confianza (`ForwardedHeaders__KnownNetworks__0`) o el Terraform; si el diagnóstico muestra que está mal, se reporta al líder.
- HSTS en Identidad y Mercado (no tienen salida pública).
- Precarga en la lista HSTS preload del navegador.
- **Dependencia con BUG-001:** el humo del CI (job `dast`, BUG-001 / KNOCK-238) corre contra `http://localhost`, donde HSTS no sale a propósito (TC-BUG-002-04); solo podrá comprobarlo cuando BUG-002 esté desplegado y el humo apunte al gateway desplegado.

## 4. Contratos API y eventos
- Ninguno (solo un encabezado de respuesta).

## 5. Modelo de datos
- Ninguno.

## 6. Seguridad, privacidad y amenazas
| Amenaza | Control | Caso que lo prueba |
|---|---|---|
| Alteración / intermediario: primer acceso por HTTP sin HSTS | Encabezado en toda respuesta del gateway, con `max-age` y `includeSubDomains` | TC-BUG-002-01, 02 |
| Confianza indebida en `X-Forwarded-Proto` suplantado | El encabezado de respuesta no depende de ese valor; la red de confianza sigue limitada al ingreso | TC-BUG-002-02 |
| Bloqueo accidental de `localhost` en desarrollo | No se envía en Development | TC-BUG-002-04 |

## 7. Pantallas
—

## 8. Pruebas, gates y límites
**Plan de pruebas** (Sí/No con motivo; meta de mutación):

| Tipo | ¿Aplica? | Motivo / herramienta |
|---|---|---|
| Unitarias | Sí | Opciones de `max-age` y valores por defecto |
| Integración / Seguridad | Sí | Host real del gateway (rutas anónimas, 401, 404, 429) |
| Contrato / Base de datos | No | Sin endpoints ni colecciones |
| Verificación en vivo | Sí (comando) | `curl -D` contra el gateway desplegado, a cargo de quien opera Azure |

**Gates:** ver `AGENTS.md §5` (Definición de terminado).
**Límites y dudas abiertas** (las resuelve una persona antes de aprobar; no se inventan):
1. **Causa real en Azure.** La hipótesis anterior no se puede comprobar sin acceso al entorno. Propuesta: si el diagnóstico local no basta, el líder confirma con `curl -D` y los registros del ingreso cuál IP ve el gateway.
2. **Configuración de HSTS en el gateway.** Hoy solo Identidad y Mercado tienen `Security:Hsts` (`SecuritySettings`); el gateway no. Propuesta: agregar la misma sección al gateway con los valores por defecto de `docs/security-headers.md` (365 días, `includeSubDomains`, sin `preload`) y la validación de que sea mayor que cero.
3. **Despliegue.** El cierre del bug exige un despliegue del gateway; lo hace el líder.

## Nota de enmienda (2026-11-27, HSTS en el ambiente de desarrollo desplegado)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-27» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** el ambiente `dev` desplegado corre con el entorno `Development` y por eso no envía `Strict-Transport-Security`, aunque se atiende por HTTPS. Pasarlo a `Production` hoy dejaría el chat sin envío de mensajes, porque Mensajería aún no tiene la moderación de la spec 031.
- Se agrega `Security:Hsts:SendInDevelopment` (booleano, por omisión `false`) en el gateway. Con `true`, el encabezado se envía también en `Development`, con los mismos valores de TC-BUG-002-03, salvo cuando el nombre de host de la petición es `localhost`, `127.0.0.1` o `::1`.
- TC-BUG-002-04 se lee: «Dado el entorno Development sin esa opción, o una petición a `localhost`, no se envía». Fuera de `Development` nada cambia.
- Terraform define la variable solo en el perfil del ambiente desplegado de desarrollo. La aplica una persona.
- **CA-E01:** Dado `Development` con la opción activa y un host que no es local, cuando responde el gateway, entonces la respuesta lleva `Strict-Transport-Security` sin `preload`.
- **CA-E02:** Dado `Development` con la opción activa y el host `localhost`, o con la opción apagada, entonces no se envía.
- Los navegadores recuerdan el encabezado hasta un año para ese host y sus subdominios: retirar la opción no lo borra de quien ya lo recibió.

## Aprobación
- **Nota editorial (2026-11-29):** las notas de enmienda de esta spec que dicen «propuesta sin firma», «sin firmar» o «pendiente de la firma» conservan el texto con que se firmaron; la firma de cada una es la línea «Enmienda …» marcada en esta sección, no el estado escrito en la nota.
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-10
- [x] Sin conflicto con la constitución
- [x] Enmienda 2026-11-27 — nombre: José Julián Hernández Hernández fecha: 2026-11-27
- **Estados:** Borrador (agente) → Aprobada (persona; habilita el código) → Firmada (tras el merge)
