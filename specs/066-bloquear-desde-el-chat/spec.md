# Spec 066 — Bloquear a la otra parte desde una conversación, antes de elegir cotización

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`
> **Jira:** KNOCK-266 (relacionada con KNOCK-96) · **Sprint:** 5 · **Responsable:** por asignar
> **Otra parte en:** knock-frontend: spec 047 §13 (lo deja pendiente) y spec 033 (bloqueos y reportes). La app necesita su propia enmienda o spec; los nombres que comparte con esta están en §5.1.
> **Servicios:** Identidad (`Safety`) y Mensajería (`Conversaciones`)
> **Fuentes:** specs 030 (R-02, R-05, R-06), 043 (R-16 a R-19, R-23, R-24, R-26, R-27 y su nota de enmienda del 2026-11-23), 020 (404 uniforme), 054 (bandeja de salida) y 056 (autenticación entre servicios)
> **Enmienda que acompaña a esta spec:** nota de enmienda del 2026-11-28 en la spec 043 (aprobada), firmada el 2026-11-28 (línea «Enmienda 2026-11-28» de la sección Aprobación de la 043).
> **Skills:** `security-core`, `vertical-slice-api`, `testing-strategy-backend`

## 1. Objetivo
Que el cliente o el técnico puedan bloquear a la otra parte desde el chat aunque todavía no se haya elegido una cotización. La conversación no entrega el identificador de la otra persona (spec 030, R-06), así que la app no puede llamar a `POST /api/v1/usuarios/{id}/bloqueo`. Esta spec permite bloquear **por conversación**: el servidor averigua quién es la otra parte y ningún identificador suyo llega a la app, ni al bloquear ni después en la lista de bloqueos.

## 2. Historia y alcance
**2.1 Historia.** Como participante de una conversación, quiero bloquear a la otra parte sin tener que elegirla antes, para dejar de recibir sus mensajes, y poder deshacerlo después desde Ajustes.

**2.2 Dentro**
- `POST /api/v1/me/bloqueos/conversaciones/{conversacionId}`: bloquea a la otra parte y devuelve un identificador **opaco** del bloqueo.
- `GET /api/v1/me/bloqueos/conversaciones`: lista los bloqueos hechos así, con la etiqueta que el chat ya mostraba.
- `DELETE /api/v1/me/bloqueos/{bloqueoId}`: deshace un bloqueo propio por su identificador opaco, sea cual sea su origen.
- Una ruta interna de Mensajería que le dice a Identidad quién es la otra parte y qué etiqueta mostraba el chat.
- El bloqueo resultante es el mismo de la spec 043: misma colección, mismos eventos y mismos efectos.

**2.3 Fuera**
- Agregar identificadores de la otra persona a la respuesta de la conversación o de sus mensajes (la spec 030 no cambia).
- Reportar desde el chat antes de elegir (falta decidir qué recibe el panel): otra spec.
- Cambiar BLO-01, BLO-02 o los efectos del bloqueo de la spec 043. BLO-03 cambia solo como dice la enmienda del 2026-11-28 de esa spec (§8).
- La pantalla de la app.

## 3. Requisitos
- **R-01:** Las tres rutas públicas exigen JWT. La persona que actúa es siempre la del `sub` (spec 043, R-24); `POST` y `DELETE` no tienen cuerpo, y cualquier identificador de persona enviado se ignora.
- **R-02:** **Quién es la otra parte.** Identidad pide los datos a Mensajería por `GET /api/v1/interno/conversaciones/{conversacionId}/contraparte`, con la credencial de servicio de Identidad (spec 056): un permiso nuevo y exclusivo, `conversacion_contraparte`, y el `sub` de quien pide como reclamo firmado `usuarioId`. La ruta no se publica en la puerta de entrada y no acepta el JWT de una persona.
- **R-03:** Mensajería responde `200 { contraparteUsuarioId, etiqueta }` solo si `usuarioId` es uno de los dos participantes guardados; si la conversación no existe o es ajena, 404. No consulta a Mercado ni devuelve otros datos. **`etiqueta`** es el texto que la propia conversación mostraba a quien pide como `contraparte.nombre` (spec 030, R-06) seguido de « · » y el `servicio` de esa conversación: para el cliente, el nombre público del técnico («Marcos R. · Plomería»); para el técnico, «Cliente de {colonia} · {servicio}». Nunca el nombre del cliente, que el chat no le muestra al técnico. Se recorta a 80 caracteres, sin caracteres de control.
- **R-04:** **Nada de la otra parte sale de Identidad.** Identidad no entrega `contraparteUsuarioId` en ninguna respuesta, error, registro ni traza, y no lo escribe en ningún campo que alguna ruta pública devuelva. Del bloqueo solo salen su `bloqueoId`, la `etiqueta` y la fecha, y solo a quien lo hizo.
- **R-05:** `POST` crea el bloqueo con las reglas de BLO-01 (spec 043, R-16 y R-17): un solo registro por par (`bloqueaId`, `bloqueadoId`), con `origen = conversacion` y la `etiqueta` guardada tal como la devolvió Mensajería en ese momento (no se actualiza después). Responde `201 { bloqueoId }`. **Idempotencia:** no hay `Idempotency-Key` (spec 043, R-27); si el par ya está bloqueado, sea cual sea el origen, responde `409 already_blocked`, sin otro evento y sin cambiar el bloqueo existente. Dos peticiones simultáneas dejan un solo bloqueo y un solo `BloqueoCreado`, por el índice único de la spec 043. La app trata 409 como «ya está bloqueado».
- **R-06:** **Conversación cerrada.** Se puede bloquear con la conversación abierta o cerrada, mientras la persona sea participante. Un bloqueo sobre una conversación ya cerrada no la modifica.
- **R-07:** `bloqueoId` es el identificador del documento del bloqueo, tal como lo asigna la base (spec 043, §6); no contiene ni se deriva de ningún identificador de persona ni de conversación.
- **R-08:** `DELETE /api/v1/me/bloqueos/{bloqueoId}` quita el bloqueo cuyo `bloqueaId` es el `sub` de quien llama y responde `204`. Un `bloqueoId` inexistente, ajeno o de un bloqueo ya deshecho responde `404 block_not_found`, igual en los tres casos; con un formato inválido, `422` con `errors.bloqueoId` sin repetir el valor. No consulta a Mensajería. No quita el bloqueo que la otra persona tenga. Repetirlo responde 404. Sirve para los bloqueos hechos por conversación y para los hechos por identificador (BLO-01).
- **R-09:** **Lista.** `GET /api/v1/me/bloqueos/conversaciones` devuelve `{ items: [{ bloqueoId, etiqueta, bloqueadoEn }], nextCursor? }` solo con los bloqueos propios de `origen = conversacion`, del más reciente al más antiguo, con cursor opaco y `limite` de 1 a 50 (20 por omisión), como BLO-03. No incluye `usuarioId`, nombre, foto, `conversacionId` ni `solicitudId`. Los bloqueos de `origen = usuario` siguen en `GET /api/v1/me/bloqueos` (spec 043, BLO-03), que no devuelve los de origen `conversacion`.
- **R-10:** **404 uniforme.** Conversación inexistente o ajena: `404 conversation_not_found`, con el mismo cuerpo y casi el mismo tiempo de respuesta en ambos casos. `conversacionId` mal formado: `422` con `errors.conversacionId` sin repetir el valor.
- **R-11:** Si Mensajería no responde en 3 segundos, falta la configuración o rechaza la credencial, Identidad responde `503 messaging_unavailable` y no crea nada.
- **R-12:** El bloqueo y su `BloqueoCreado` se escriben en la bandeja de salida en la misma transacción, como en la spec 043; de ahí salen el cierre de la conversación (con el motivo de cierre ya existente que usa la spec 043, para que quien fue bloqueada no vea un cierre distinto, R-17) y las proyecciones. Deshacer escribe `BloqueoEliminado` igual. El evento no cambia: no lleva `origen` ni `etiqueta`. No se avisa a la otra persona.
- **R-13:** **Después de deshacer**, la conversación vuelve al estado que Mercado indique para ese par (spec 030, R-03); si ya no está permitida, sigue cerrada. Con Mercado dándola por abierta, se puede volver a escribir en 60 segundos como máximo (spec 030, R-09).
- **R-14:** **Límites.** `POST` y `DELETE` comparten la política `bloqueos` (30 por hora por persona, spec 043, R-26); la lista usa `seguridad-leer` (120 por minuto). Por encima, 429 con `Retry-After`. El límite se aplica antes de consultar a Mensajería.
- **R-15:** Las respuestas llevan `Cache-Control: private, no-store`. Los registros solo llevan método, plantilla de ruta, estado, código y latencia: ni `conversacionId`, ni `bloqueoId`, ni la `etiqueta`, ni identificadores de personas (spec 011).
- **R-16:** **Contrato.** Solo se agregan rutas y esquemas (`ChatBlockCreated`, `ChatBlockedPage`, `ChatBlockedItem`) y el campo `bloqueoId` en cada elemento de BLO-03 (ver la enmienda a la spec 043); no se quita ni se renombra nada, de modo que `oasdiff breaking` (spec 034) no reporte errores. Las tres rutas públicas entran en `openapi.identity.v1.json` y `openapi.publico.v1.json`; la ruta interna, solo en `openapi.messaging.v1.json` (como `/interno/bloqueos`) y no en el público.

## 4. Criterios de aceptación
- **CA-01:** Dado el cliente de una conversación sin cotización elegida, cuando llama `POST`, entonces responde 201 con `{ bloqueoId }`, queda un solo bloqueo del cliente hacia el técnico con la etiqueta que el chat mostraba y un solo `BloqueoCreado`.
- **CA-02:** Dado el técnico de esa conversación, cuando llama `POST`, entonces ocurre lo mismo en su dirección y la etiqueta es «Cliente de {colonia} · {servicio}», sin el nombre del cliente.
- **CA-03:** Dado un bloqueo ya creado (por conversación o por identificador), cuando se repite `POST`, entonces responde 409 `already_blocked` sin otro evento ni cambios; y dadas dos llamadas simultáneas, queda un solo bloqueo y un solo evento.
- **CA-04:** Dada una persona ajena y un identificador inexistente, cuando llama `POST`, entonces responde 404 `conversation_not_found` con el mismo cuerpo y no cambia nada.
- **CA-05:** Dadas las respuestas, errores, registros y trazas de las rutas públicas de esta spec y de `GET /api/v1/me/bloqueos`, cuando se inspeccionan con un bloqueo hecho por conversación, entonces no contienen el identificador, nombre real ni teléfono de la otra parte, ni `conversacionId` en la lista.
- **CA-06:** Dada la ruta interna, cuando se llama sin credencial, con el JWT de una persona, con otro emisor, sin el permiso `conversacion_contraparte` o por la puerta de entrada, entonces no entrega nada (401, 403 o 404 según el caso).
- **CA-07:** Dado un `usuarioId` firmado que no participa en la conversación, cuando Identidad pide la contraparte, entonces Mensajería responde 404.
- **CA-08:** Dada Mensajería caída o sin configuración, cuando se llama `POST`, entonces 503 `messaging_unavailable` y no se crea nada.
- **CA-09:** Dado un bloqueo propio creado por conversación, cuando se llama `DELETE` con su `bloqueoId`, entonces 204 y un solo `BloqueoEliminado`; repetido, 404 `block_not_found`; el bloqueo de la otra persona no cambia; y con el `bloqueoId` de otra persona, de uno inexistente o de uno deshecho, el cuerpo del 404 es el mismo.
- **CA-10:** Dado el bloqueo ya entregado a Mensajería, cuando cualquiera de las dos intenta escribir, entonces no puede y a la bloqueada no se le dice por qué; y tras deshacerlo, si Mercado da la conversación por abierta, vuelve a poder en 60 segundos como máximo.
- **CA-11:** Dada una petición sin token, entonces 401; con identificador mal formado, 422 sin repetir el valor; por encima de 30 por hora en `POST`/`DELETE` o de 120 por minuto en la lista, 429 con `Retry-After`.
- **CA-12:** Dada una conversación cerrada de la que la persona es participante, cuando llama `POST`, entonces 201 y la conversación sigue como estaba.
- **CA-13:** Dados un bloqueo por conversación y otro por identificador, cuando la persona consulta, entonces `GET /api/v1/me/bloqueos/conversaciones` trae solo el primero con `{ bloqueoId, etiqueta, bloqueadoEn }`, `GET /api/v1/me/bloqueos` trae solo el segundo (con su `bloqueoId`), ambos paginan por cursor y `limite=51` responde 422.
- **CA-14:** Dado el contrato publicado, cuando se leen `docs/openapi.identity.v1.json` y `docs/openapi.publico.v1.json`, entonces están las tres rutas con sus respuestas, no está la ruta interna, y `oasdiff breaking` contra la rama destino no reporta errores.
- **CA-15:** Dada la etiqueta de un técnico que cambia su nombre público después del bloqueo, cuando el cliente consulta la lista, entonces sigue viendo la etiqueta guardada al bloquear.

**4.1 Criterio → prueba prevista**

| Criterio | Prueba prevista |
|---|---|
| CA-01 a CA-03, CA-08 a CA-10, CA-12, CA-13, CA-15 | `IntegrationTest/Safety/Spec066BloqueoPorConversacionTests` (MongoDB real) |
| CA-04 a CA-07, CA-11 | `SecurityTest/Safety/Spec066SeguridadTests` |
| CA-14 | `ContractTest/Spec066ContractTests` y el trabajo de oasdiff del CI |

## 5. Contrato
| Ruta | Quién | Éxito | Errores |
|---|---|---|---|
| `POST /api/v1/me/bloqueos/conversaciones/{conversacionId}` | participante | `201 { bloqueoId }` | `401`, `404 conversation_not_found`, `409 already_blocked`, `422`, `429`, `503 messaging_unavailable` |
| `GET /api/v1/me/bloqueos/conversaciones` | persona con sesión | `200 { items: [{ bloqueoId, etiqueta, bloqueadoEn }], nextCursor? }` | `400` (cursor ilegible), `401`, `422`, `429` |
| `DELETE /api/v1/me/bloqueos/{bloqueoId}` | dueño del bloqueo | `204` | `401`, `404 block_not_found`, `422`, `429` |
| `GET /api/v1/interno/conversaciones/{conversacionId}/contraparte` (Mensajería, red interna) | Identidad | `200 { contraparteUsuarioId, etiqueta }` | `401`, `403 service_not_allowed`, `404` |

Las rutas públicas caen en `/api/v1/me/{**resto}`, que la puerta de entrada ya envía a Identidad con sesión. Se confirma con una prueba (CA-14).

### 5.1 Nombres compartidos con la app
| Qué | Valor |
|---|---|
| Crear | `POST /api/v1/me/bloqueos/conversaciones/{conversacionId}` → `201 { bloqueoId }` |
| Lista de bloqueos de chat | `GET /api/v1/me/bloqueos/conversaciones` → `{ items: [{ bloqueoId, etiqueta, bloqueadoEn }], nextCursor? }` |
| Deshacer (cualquier origen) | `DELETE /api/v1/me/bloqueos/{bloqueoId}` → `204` |
| Lista por identificador (BLO-03) | `GET /api/v1/me/bloqueos`: igual que hoy, más `bloqueoId`; sin los bloqueos hechos por conversación |
| Códigos de error | `conversation_not_found` (404), `already_blocked` (409), `block_not_found` (404), `messaging_unavailable` (503) |
| Límite | política `bloqueos`, 30 por hora, con `Retry-After` |
| Lo que la app muestra | `etiqueta` tal cual; nunca nombre, foto ni identificador de la otra parte |
| Comportamiento esperado de la app | un 409 al crear se trata como «ya bloqueado»; el menú del chat puede ofrecer «Bloquear» con la conversación abierta o cerrada |

## 6. Modelo de datos
Colección `bloqueos` (spec 043, §6): dos campos opcionales que agrega la enmienda del 2026-11-28 a esa spec, `origen` (`usuario` o `conversacion`; los documentos sin el campo se leen como `usuario`) y `etiqueta` (texto de hasta 80 caracteres, solo con `origen = conversacion`). Sin índices nuevos: el único compuesto de la spec 043 sigue impidiendo duplicados, y `_id` sirve de `bloqueoId`. Mensajería y Mercado no reciben ninguno de los dos campos.

## 7. Arquitectura y componentes
Identidad: tres acciones en `Safety` y un cliente HTTP hacia Mensajería, con el esquema de firma que Identidad ya usa en sus llamadas internas. Mensajería: un controlador interno de lectura. Ningún servicio lee la base de otro (spec 001, R-03).

## 8. Dependencias
- Specs 030, 043 (con la enmienda del 2026-11-28 firmada), 054 y 056.
- En el despliegue, Mensajería tiene que admitir el permiso nuevo del emisor Identidad; no se prevé un secreto nuevo (se verifica al implementar).
- **Enmienda a la spec 043** (aprobada), escrita junto con esta spec y firmada el 2026-11-28: BLO-03 deja de listar los bloqueos de `origen = conversacion`, cada elemento suma `bloqueoId`, y `bloqueos` suma `origen` y `etiqueta`. Sin esa enmienda, el contenido de BLO-03 (R-19 y CA-29) contradiría esta spec.

## 9. Amenazas y controles
| Amenaza | Control | Caso |
|---|---|---|
| Obtener el identificador o el nombre de la otra persona por el chat o por la lista | No sale en la conversación ni en estas respuestas; la lista usa la etiqueta que el chat ya mostraba y un identificador opaco | CA-05, CA-13 |
| Bloquear en nombre de otra persona | `sub` del token y participación comprobada | CA-04, CA-07 |
| Usar la ruta interna desde fuera o con otra credencial | Credencial de servicio con permiso exclusivo; sin ruta en la puerta de entrada | CA-06 |
| Averiguar si una conversación o un bloqueo ajeno existe | 404 uniforme con el mismo cuerpo | CA-04, CA-09 |
| Probar identificadores en bloque | Límite de 30 por hora antes de consultar a Mensajería | CA-11 |
| Quedar a medias por una caída | Falla cerrada | CA-08 |
| Dos bloqueos o dos eventos por un reintento | Índice único y 409 | CA-03 |
| La etiqueta o el identificador quedan en registros | Registros sin ellos | CA-05 |

## 10. Plan de pruebas
Integración con MongoDB real y los dos servicios, seguridad negativa, contrato y oasdiff.

## 11. Escenarios
**Positivo:** el cliente pregunta, recibe un mensaje molesto y bloquea antes de elegir; después lo ve en Ajustes como «Marcos R. · Plomería» y lo deshace. **Negativo:** una persona ajena prueba identificadores de conversación. **Error esperado:** Mensajería no responde (503). **Límite:** bloquear en una conversación ya cerrada; repetir el bloqueo (409).

## 12. Definición de terminado
CA-01 a CA-15 con prueba, `python scripts/sdd_lint.py --trace 066` en OK, OpenAPI regenerado, `docs/endpoints.md` y `docs/rate-limit-matrix.md` al día, enmienda a la spec 043 firmada, gates de `AGENTS.md §5` y memoria.

## 13. Decisiones pendientes de quien aprueba
- **D-01 (resuelta en este borrador):** el identificador se resuelve por conversación y no se agrega `contraparte.usuarioId` a la conversación, que contradiría la spec 030 (R-06 y CA-14). Se firma con esta spec.
- **D-02 (resuelta en este borrador):** la lista de bloqueos de chat muestra la `etiqueta` que el chat ya mostraba y un `bloqueoId` opaco; el nombre público del cliente nunca llega al técnico. Las alternativas descartadas son dejar BLO-03 como estaba (revelaría el nombre del cliente al técnico) y ofrecer el bloqueo solo al cliente. La firma de esta spec y de la enmienda a la 043 las acepta.
- **D-03 (resuelta en este borrador):** se permite bloquear desde una conversación cerrada.

## 14. Decisiones tomadas sin consulta
1. **Identidad pregunta a Mensajería** y no al revés: los bloqueos son de Identidad y ya existen llamadas internas de Identidad a Mensajería.
2. **409 al repetir**, igual que BLO-01, sin `Idempotency-Key`. Alternativa: 201 idempotente.
3. **Deshacer por `bloqueoId`** y no por conversación: no necesita a Mensajería y sirve también desde Ajustes.
4. **La etiqueta se guarda al bloquear** y no se refresca: no depende de Mensajería después y no revela cambios posteriores.

## 15. Riesgos y limitaciones
- El efecto en el chat llega por evento: puede tardar unos segundos.
- Dos conversaciones con la misma etiqueta (por ejemplo dos clientes de la misma colonia con el mismo servicio) se distinguen solo por la fecha del bloqueo.
- Si el técnico cambia su nombre público, la lista del cliente conserva el anterior.

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-28
- [x] Sin conflicto con la constitución
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
