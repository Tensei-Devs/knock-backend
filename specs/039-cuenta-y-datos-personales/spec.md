# Spec 039 — Cuenta y datos personales: cambio de número, recuperación de acceso, exportación, consentimientos y eliminación

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`
> **Origen:** `Documentacion/00_Profesores/Desarrollo_Movil/Entregables/Knock_Endpoints_CRUD.xlsx` (revisión 2026-11-02): endpoints USR-03, USR-04, USR-05, USR-06, USR-07, USR-08, USR-09, USR-10, USR-11.
> **Claves de trabajo:** KNOCK-266 (tarea paraguas de las specs de los endpoints del Excel) · **Sprint:** por definir · **Prioridad:** por definir
> **Servicio:** Identidad (`Knock.Identity.Api`) · **Módulo:** `Account` · **Colecciones:** `usuarios`
> **Responsable sugerido:** por asignar (Alexis o Guillermo) · Erick consume el contrato (frontend 029)

## 1. Objetivo
Definir y especificar los endpoints USR-03, USR-04, USR-05, USR-06, USR-07, USR-08, USR-09, USR-10, USR-11 del Excel de endpoints para que el equipo los implemente con el mismo estilo, seguridad y pruebas que las specs 020 a 037. Como persona con cuenta, quiero cambiar mi número, recuperar mi acceso, exportar mis datos, revisar mis consentimientos y eliminar mi cuenta, para tener control de mis datos personales.

## 2. Historia y alcance
**2.1 Historia**
- Como persona con cuenta, quiero cambiar mi número, recuperar mi acceso, exportar mis datos, revisar mis consentimientos y eliminar mi cuenta, para tener control de mis datos personales.

**2.2 Dentro**
- `POST /api/v1/me/cambio-numero` (USR-03): Comprueba que el número nuevo no pertenece a otra cuenta, antes de que la app gaste un SMS de Firebase.
- `POST /api/v1/me/cambio-numero/confirmar` (USR-04): Confirma el cambio con el token de Firebase del número nuevo, cambia el celular, cierra las demás sesiones y deja el aviso `sesion_revocada` en ellas.
- `POST /api/v1/recuperacion-acceso` (USR-05): Inicia la recuperación de acceso con el número nuevo verificado por Firebase; crea un caso para la cola del panel (spec 053) y siempre responde igual.
- `POST /api/v1/me/exportaciones` (USR-06): Pide la descarga de todos los datos propios; se entrega en 48 horas.
- `GET /api/v1/me/consentimientos` (USR-07): Lista los consentimientos con su versión y fecha.
- `PUT /api/v1/me/consentimientos` (USR-08): Activa o retira consentimientos opcionales (promociones, encuestas, recomendaciones).
- `GET /api/v1/me/pendientes` (USR-09): Lista lo que hay pendiente antes de eliminar la cuenta: citas y cotizaciones abiertas.
- `POST /api/v1/me/eliminacion` (USR-10): Programa la eliminación de la cuenta con 7 días de gracia; cancela de inmediato las solicitudes abiertas y las cotizaciones pendientes.
- `POST /api/v1/me/eliminacion/cancelar` (USR-11): Cancela la eliminación durante los 7 días de gracia.
- Los índices y las reglas de cada campo de las colecciones de §6, el límite de peticiones y la documentación del contrato.

**2.3 Fuera**
- La implementación: esta spec solo se escribe; las tareas se activan cuando una persona la apruebe y lo indique.
- Pantallas y textos de la app: los define la spec de frontend 029.
- Endpoints de otras colecciones o de otras specs (020 a 038) que el Excel nombra distinto: se anotan en §15.

## 3. Requisitos
- **R-01:** `POST /api/v1/me/cambio-numero` (crear (acción)): Comprueba que el número nuevo no pertenece a otra cuenta, antes de que la app gaste un SMS de Firebase. Lo puede llamar: persona con sesión (cliente o técnico). Responde 204 cuando sale bien.
- **R-02:** Entrada de `POST /api/v1/me/cambio-numero`: Cuerpo: celularNuevo (E.164 de México). Un valor inválido responde 422 con `errors.<campo>` sin repetirlo; un cuerpo ilegible, 400.
- **R-03:** Estados de `POST /api/v1/me/cambio-numero`: 409 `phone_already_registered` (el número ya pertenece a otra cuenta). Los códigos de negocio van en inglés y en snake_case.
- **R-04:** `POST /api/v1/me/cambio-numero/confirmar` (actualizar (acción)): Confirma el cambio con el token de Firebase del número nuevo, cambia el celular, cierra las demás sesiones y deja el aviso `sesion_revocada` en ellas. Lo puede llamar: persona con sesión (cliente o técnico). Responde 200 cuando sale bien.
- **R-05:** Entrada de `POST /api/v1/me/cambio-numero/confirmar`: Cuerpo: firebaseIdToken (del número nuevo). Un valor inválido responde 422 con `errors.<campo>` sin repetirlo; un cuerpo ilegible, 400.
- **R-06:** Estados de `POST /api/v1/me/cambio-numero/confirmar`: 409 (el número ya pertenece a otra cuenta). El código de negocio de cada conflicto va en inglés y en snake_case, y se define al implementar.
- **R-07:** `POST /api/v1/recuperacion-acceso` (crear (acción)): Inicia la recuperación de acceso con el número nuevo verificado por Firebase; crea un caso para la cola del panel (spec 053) y siempre responde igual. Lo puede llamar: cualquier persona, sin sesión. Responde 202 cuando sale bien.
- **R-08:** Entrada de `POST /api/v1/recuperacion-acceso`: Cuerpo: firebaseIdToken (del número nuevo), celularAnterior, tipo (tecnico|cliente). Un valor inválido responde 422 con `errors.<campo>` sin repetirlo; un cuerpo ilegible, 400.
- **R-09:** `POST /api/v1/me/exportaciones` (crear (acción)): Pide la descarga de todos los datos propios; se entrega en 48 horas. Lo puede llamar: persona con sesión (cliente o técnico). Responde 202 cuando sale bien.
- **R-10:** Estados de `POST /api/v1/me/exportaciones`: 409 `export_in_progress` (ya hay una en curso). Los códigos de negocio van en inglés y en snake_case.
- **R-11:** `GET /api/v1/me/consentimientos` (leer todos): Lista los consentimientos con su versión y fecha. Lo puede llamar: persona con sesión (cliente o técnico). Responde 200 cuando sale bien.
- **R-12:** `PUT /api/v1/me/consentimientos` (actualizar): Activa o retira consentimientos opcionales (promociones, encuestas, recomendaciones). Lo puede llamar: persona con sesión (cliente o técnico). Responde 200 cuando sale bien.
- **R-13:** Entrada de `PUT /api/v1/me/consentimientos`: Cuerpo: tipo, vigente. Un valor inválido responde 422 con `errors.<campo>` sin repetirlo; un cuerpo ilegible, 400.
- **R-14:** `GET /api/v1/me/pendientes` (leer todos): Lista lo que hay pendiente antes de eliminar la cuenta: citas y cotizaciones abiertas. Lo puede llamar: persona con sesión (cliente o técnico). Responde 200 cuando sale bien.
- **R-15:** `POST /api/v1/me/eliminacion` (crear (acción)): Programa la eliminación de la cuenta con 7 días de gracia; cancela de inmediato las solicitudes abiertas y las cotizaciones pendientes. Lo puede llamar: persona con sesión (cliente o técnico). Responde 202 cuando sale bien.
- **R-16:** Entrada de `POST /api/v1/me/eliminacion`: Cuerpo: confirmacion (el texto ELIMINAR), firebaseIdToken si la sesión tiene más de 24 horas, motivo opcional. Un valor inválido responde 422 con `errors.<campo>` sin repetirlo; un cuerpo ilegible, 400.
- **R-17:** Estados de `POST /api/v1/me/eliminacion`: 409 `deletion_not_allowed` (ya está programada o hay una visita en curso). Los códigos de negocio van en inglés y en snake_case.
- **R-18:** `POST /api/v1/me/eliminacion/cancelar` (actualizar (acción)): Cancela la eliminación durante los 7 días de gracia. Lo puede llamar: persona con sesión (cliente o técnico). Responde 200 cuando sale bien.
- **R-19:** Estados de `POST /api/v1/me/eliminacion/cancelar`: 409 `no_deletion_scheduled`. Los códigos de negocio van en inglés y en snake_case.
- **R-20:** **Cambio de número (USR-03 y USR-04).** El SMS lo envía Firebase en el teléfono (spec 015), no el backend. `POST /me/cambio-numero` (USR-03) solo **comprueba que `celularNuevo` (E.164 de México) no pertenece a otra cuenta** antes de que la app gaste un SMS: responde 204 si está libre y 409 `phone_already_registered` si no; admite 3 comprobaciones por hora y por persona. `POST /me/cambio-numero/confirmar` (USR-04) recibe el `firebaseIdToken` del número nuevo, lo valida igual que el inicio de sesión (spec 015 R-02: firma, emisor, destinatario, vencimiento y número verificado), cambia el celular (protegido como en el registro), cierra las demás sesiones conservando la actual (specs 016 y 018) y antes de cerrarlas les deja el aviso `sesion_revocada` (spec 037).
- **R-21:** **Recuperación de acceso (USR-05).** Es pública y limitada (3 por hora por IP y por número). La persona prueba que controla el número nuevo con el `firebaseIdToken` de ese número y envía `celularAnterior` y `tipo` (`tecnico` o `cliente`). **Siempre responde 202** sin revelar si la cuenta existe; si existe, crea un caso en `recuperaciones` (estado `pendiente`) que aparece en la cola del panel (spec 053, tipo `recuperacion`) con datos que el revisor ya conoce (nombre, colonia, fecha de la última solicitud y, si es técnico verificado, la comparación de selfie de la spec 025). No cambia ningún dato hasta que un verificador la apruebe; al aprobarla se cambia el número como en USR-04 y se cierran todas las sesiones anteriores. Un caso sin decidir vence a los 7 días (tarea `VencerRecuperacion`, spec 054).
- **R-22:** **Exportación (USR-06).** Una sola exportación en curso por persona. Se prepara con la tarea `PrepararExportacion` (spec 054): Identidad junta sus datos y pide los de Mercado y Mensajería por rutas internas con el token de la spec 037, arma un ZIP con un archivo JSON por servicio en el contenedor privado `exportaciones` de la cuenta de almacenamiento privada de la spec 025 (ciclo de vida de 7 días) y avisa a la persona con un enlace firmado de 24 horas. Se entrega dentro de las 48 horas que fija el Excel. Contiene solo datos propios. *(Enmienda 2026-11-23, aprobada por José Julián Hernández Hernández el 2026-11-24: el aviso no lleva enlace; ver la nota al final.)*
- **R-23:** **Consentimientos (USR-07 y USR-08).** Los opcionales son `promociones`, `encuestas` y `recomendaciones`; los obligatorios (aviso de privacidad y términos) no se retiran por esta ruta. Cada cambio guarda tipo, versión y fecha, y retirar un consentimiento surte efecto de inmediato. Un `tipo` fuera de la lista responde 422.
- **R-24:** **Pendientes antes de eliminar (USR-09).** Devuelve solo conteos e identificadores de sus citas y cotizaciones abiertas (consulta interna a Mercado), sin datos de otras personas; sin paginación, con un máximo de 50.
- **R-25:** **Eliminación (USR-10 y USR-11).** Se confirma con el texto exacto `ELIMINAR`; si la sesión tiene más de 24 horas, la app pide además re-autenticar con Firebase y envía el `firebaseIdToken`. `motivo` opcional de hasta 200 caracteres. Programa `EliminarCuenta` a 7 días (spec 054) y **al programarla** cancela las solicitudes abiertas y las cotizaciones pendientes de la persona, avisando a la otra parte; si hay una visita `en_curso` responde 409 `deletion_not_allowed`. Durante la gracia puede cancelar. **Al ejecutarse**, las visitas `confirmada` que queden se cancelan como cancelación tardía con aviso a la otra parte, se borran sus datos personales, direcciones y fotos de verificación, se anonimizan sus opiniones (spec 051) y se cierran sus sesiones. La cancelación deja la tarea `hecha` sin efecto.
- **R-26:** **Sin datos personales en registros.** Ninguna de estas rutas escribe celulares, códigos ni textos de motivo en los registros; el aviso al número anterior no repite el número nuevo completo.
- **R-27:** La persona de cada operación es siempre la del `sub` del token; ningún cuerpo, ruta o consulta acepta el identificador de otra persona para actuar en su nombre, y un identificador ajeno enviado en el cuerpo se ignora.
- **R-28:** Los errores usan ProblemDetails con `correlationId` y `traceId`; los registros llevan método, ruta, estado y correlación, sin teléfono, dirección, coordenadas, nombres ni textos escritos por la persona (spec 011).
- **R-29:** Por encima del límite de peticiones responde 429 con `Retry-After`; cada ruta tiene su límite registrado en `docs/rate-limit-matrix.md` y los cuerpos se limitan según la spec 009 (413 si lo exceden).
- **R-30:** Las rutas que crean algo no usan `Idempotency-Key` (retirado en la spec 020): la repetición se controla con la regla de estado o el índice único de §6.

## 4. Criterios de aceptación
- **CA-01:** Dado el rol «persona con sesión (cliente o técnico)», cuando llama `POST /api/v1/me/cambio-numero` con datos válidos, entonces responde 204 con lo descrito en §5.
- **CA-02:** Dada una petición sin token o con token vencido, cuando llama `POST /api/v1/me/cambio-numero`, entonces responde 401 y no ejecuta la operación.
- **CA-03:** Dado un valor inválido según las reglas de §6, cuando llama `POST /api/v1/me/cambio-numero`, entonces responde 422 con `errors.<campo>`, no repite el valor y no guarda nada.
- **CA-04:** Dado un cuerpo que no se puede leer, cuando llama `POST /api/v1/me/cambio-numero`, entonces responde 400 y no guarda nada.
- **CA-05:** Dado el caso «el número nuevo ya pertenece a otra cuenta», cuando llama `POST /api/v1/me/cambio-numero`, entonces responde 409 `phone_already_registered` con ProblemDetails y no cambia el estado.
- **CA-06:** Dado el rol «persona con sesión (cliente o técnico)», cuando llama `POST /api/v1/me/cambio-numero/confirmar` con datos válidos, entonces responde 200 con lo descrito en §5.
- **CA-07:** Dada una petición sin token o con token vencido, cuando llama `POST /api/v1/me/cambio-numero/confirmar`, entonces responde 401 y no ejecuta la operación.
- **CA-08:** Dado un valor inválido según las reglas de §6, cuando llama `POST /api/v1/me/cambio-numero/confirmar`, entonces responde 422 con `errors.<campo>`, no repite el valor y no guarda nada.
- **CA-09:** Dado un cuerpo que no se puede leer, cuando llama `POST /api/v1/me/cambio-numero/confirmar`, entonces responde 400 y no guarda nada.
- **CA-10:** Dado el caso «el número ya pertenece a otra cuenta», cuando llama `POST /api/v1/me/cambio-numero/confirmar`, entonces responde 409 con ProblemDetails y no cambia el estado.
- **CA-11:** Dado el rol «cualquier persona, sin sesión», cuando llama `POST /api/v1/recuperacion-acceso` con datos válidos, entonces responde 202 con lo descrito en §5.
- **CA-12:** Dado un valor inválido según las reglas de §6, cuando llama `POST /api/v1/recuperacion-acceso`, entonces responde 422 con `errors.<campo>`, no repite el valor y no guarda nada.
- **CA-13:** Dado un cuerpo que no se puede leer, cuando llama `POST /api/v1/recuperacion-acceso`, entonces responde 400 y no guarda nada.
- **CA-14:** Dado el rol «persona con sesión (cliente o técnico)», cuando llama `POST /api/v1/me/exportaciones` con datos válidos, entonces responde 202 con lo descrito en §5.
- **CA-15:** Dada una petición sin token o con token vencido, cuando llama `POST /api/v1/me/exportaciones`, entonces responde 401 y no ejecuta la operación.
- **CA-16:** Dado el caso «ya hay una exportación en curso», cuando llama `POST /api/v1/me/exportaciones`, entonces responde 409 `export_in_progress` con ProblemDetails y no cambia el estado.
- **CA-17:** Dado el rol «persona con sesión (cliente o técnico)», cuando llama `GET /api/v1/me/consentimientos` con datos válidos, entonces responde 200 con lo descrito en §5.
- **CA-18:** Dada una petición sin token o con token vencido, cuando llama `GET /api/v1/me/consentimientos`, entonces responde 401 y no ejecuta la operación.
- **CA-19:** Dado el rol «persona con sesión (cliente o técnico)», cuando llama `PUT /api/v1/me/consentimientos` con datos válidos, entonces responde 200 con lo descrito en §5.
- **CA-20:** Dada una petición sin token o con token vencido, cuando llama `PUT /api/v1/me/consentimientos`, entonces responde 401 y no ejecuta la operación.
- **CA-21:** Dado un valor inválido según las reglas de §6, cuando llama `PUT /api/v1/me/consentimientos`, entonces responde 422 con `errors.<campo>`, no repite el valor y no guarda nada.
- **CA-22:** Dado un cuerpo que no se puede leer, cuando llama `PUT /api/v1/me/consentimientos`, entonces responde 400 y no guarda nada.
- **CA-23:** Dado el rol «persona con sesión (cliente o técnico)», cuando llama `GET /api/v1/me/pendientes` con datos válidos, entonces responde 200 con lo descrito en §5.
- **CA-24:** Dada una petición sin token o con token vencido, cuando llama `GET /api/v1/me/pendientes`, entonces responde 401 y no ejecuta la operación.
- **CA-25:** Dado el rol «persona con sesión (cliente o técnico)», cuando llama `POST /api/v1/me/eliminacion` con datos válidos, entonces responde 202 con lo descrito en §5.
- **CA-26:** Dada una petición sin token o con token vencido, cuando llama `POST /api/v1/me/eliminacion`, entonces responde 401 y no ejecuta la operación.
- **CA-27:** Dado un valor inválido según las reglas de §6, cuando llama `POST /api/v1/me/eliminacion`, entonces responde 422 con `errors.<campo>`, no repite el valor y no guarda nada.
- **CA-28:** Dado un cuerpo que no se puede leer, cuando llama `POST /api/v1/me/eliminacion`, entonces responde 400 y no guarda nada.
- **CA-29:** Dado el caso «la eliminación ya está programada o hay una visita en curso», cuando llama `POST /api/v1/me/eliminacion`, entonces responde 409 `deletion_not_allowed` con ProblemDetails y no cambia el estado.
- **CA-30:** Dado el rol «persona con sesión (cliente o técnico)», cuando llama `POST /api/v1/me/eliminacion/cancelar` con datos válidos, entonces responde 200 con lo descrito en §5.
- **CA-31:** Dada una petición sin token o con token vencido, cuando llama `POST /api/v1/me/eliminacion/cancelar`, entonces responde 401 y no ejecuta la operación.
- **CA-32:** Dado el caso «no hay una eliminación programada que cancelar», cuando llama `POST /api/v1/me/eliminacion/cancelar`, entonces responde 409 `no_deletion_scheduled` con ProblemDetails y no cambia el estado.
- **CA-33:** Dada una persona con sesión, cuando verifica el número nuevo con Firebase y lo confirma, entonces cambia su celular, se cierran sus otras sesiones y se conserva la actual; con un número que ya es de otra cuenta responde 409 `phone_already_registered`, y a la cuarta comprobación en una hora, 429.
- **CA-34:** Dado un número que no existe y otro que sí, cuando se pide la recuperación con un número nuevo verificado, entonces ambos responden 202 igual; el caso del que sí existe aparece en la cola del panel, no cambia ningún dato hasta aprobarse y vence a los 7 días; a la cuarta solicitud en una hora responde 429.
- **CA-35:** Dada una persona sin exportación en curso, cuando la pide, entonces responde 202 y recibe un aviso con un enlace de 24 horas cuando el ZIP está listo (máximo 48 horas); una segunda mientras la primera sigue responde 409 `export_in_progress`; el archivo solo trae sus datos. *(Enmienda 2026-11-23, aprobada por José Julián Hernández Hernández el 2026-11-24: el aviso es fijo y sin enlace; la app obtiene el enlace al abrirlo; ver la nota al final.)*
- **CA-36:** Dada una persona, cuando retira `promociones`, entonces queda `vigente: false` con fecha y versión y deja de recibir esos avisos; un tipo fuera de la lista o intentar retirar uno obligatorio responde 422.
- **CA-37:** Dada una persona con citas y cotizaciones abiertas, cuando consulta sus pendientes, entonces recibe sus conteos e identificadores y ningún dato de otra persona.
- **CA-38:** Dada una persona que confirma la eliminación, cuando pasan 7 días sin cancelar, entonces se borran sus datos y se anonimizan sus opiniones y las visitas confirmadas pendientes se cancelan con aviso; si cancela antes, no se borra nada; pedirla con una visita en curso o dos veces responde 409 `deletion_not_allowed`.
- **CA-39:** Dadas estas operaciones, cuando se inspeccionan los registros, entonces no aparecen celulares completos, códigos ni motivos.
- **CA-40:** Dado un cuerpo con el identificador de otra persona, cuando se llama cualquier ruta de esta spec, entonces la operación usa el `sub` del token y no el del cuerpo.
- **CA-41:** Dada una operación con datos personales, cuando se inspeccionan los registros y las respuestas de error, entonces no aparecen esos datos.
- **CA-42:** Dada una persona que supera el límite de una ruta, cuando repite la petición, entonces responde 429 con `Retry-After` y, con un cuerpo de tamaño excesivo, 413.
- **CA-43:** Dada una operación de creación repetida por mala señal, cuando llega dos veces, entonces no deja duplicados porque lo impide la regla de estado o el índice único.

**4.1 Criterio → prueba prevista**

| Criterio | Prueba prevista |
|---|---|
| CA-01 | `Spec039Tests.Criterio01_CA_039_01` |
| CA-02 | `Spec039Tests.Criterio02_CA_039_02` |
| CA-03 | `Spec039Tests.Criterio03_CA_039_03` |
| CA-04 | `Spec039Tests.Criterio04_CA_039_04` |
| CA-05 | `Spec039Tests.Criterio05_CA_039_05` |
| CA-06 | `Spec039Tests.Criterio06_CA_039_06` |
| CA-07 | `Spec039Tests.Criterio07_CA_039_07` |
| CA-08 | `Spec039Tests.Criterio08_CA_039_08` |
| CA-09 | `Spec039Tests.Criterio09_CA_039_09` |
| CA-10 | `Spec039Tests.Criterio10_CA_039_10` |
| CA-11 | `Spec039Tests.Criterio11_CA_039_11` |
| CA-12 | `Spec039Tests.Criterio12_CA_039_12` |
| CA-13 | `Spec039Tests.Criterio13_CA_039_13` |
| CA-14 | `Spec039Tests.Criterio14_CA_039_14` |
| CA-15 | `Spec039Tests.Criterio15_CA_039_15` |
| CA-16 | `Spec039Tests.Criterio16_CA_039_16` |
| CA-17 | `Spec039Tests.Criterio17_CA_039_17` |
| CA-18 | `Spec039Tests.Criterio18_CA_039_18` |
| CA-19 | `Spec039Tests.Criterio19_CA_039_19` |
| CA-20 | `Spec039Tests.Criterio20_CA_039_20` |
| CA-21 | `Spec039Tests.Criterio21_CA_039_21` |
| CA-22 | `Spec039Tests.Criterio22_CA_039_22` |
| CA-23 | `Spec039Tests.Criterio23_CA_039_23` |
| CA-24 | `Spec039Tests.Criterio24_CA_039_24` |
| CA-25 | `Spec039Tests.Criterio25_CA_039_25` |
| CA-26 | `Spec039Tests.Criterio26_CA_039_26` |
| CA-27 | `Spec039Tests.Criterio27_CA_039_27` |
| CA-28 | `Spec039Tests.Criterio28_CA_039_28` |
| CA-29 | `Spec039Tests.Criterio29_CA_039_29` |
| CA-30 | `Spec039Tests.Criterio30_CA_039_30` |
| CA-31 | `Spec039Tests.Criterio31_CA_039_31` |
| CA-32 | `Spec039Tests.Criterio32_CA_039_32` |
| CA-33 | `Spec039Tests.Criterio33_CA_039_33` |
| CA-34 | `Spec039Tests.Criterio34_CA_039_34` |
| CA-35 | `Spec039Tests.Criterio35_CA_039_35` |
| CA-36 | `Spec039Tests.Criterio36_CA_039_36` |
| CA-37 | `Spec039Tests.Criterio37_CA_039_37` |
| CA-38 | `Spec039Tests.Criterio38_CA_039_38` |
| CA-39 | `Spec039Tests.Criterio39_CA_039_39` |
| CA-40 | `Spec039Tests.Criterio40_CA_039_40` |
| CA-41 | `Spec039Tests.Criterio41_CA_039_41` |
| CA-42 | `Spec039Tests.Criterio42_CA_039_42` |
| CA-43 | `Spec039Tests.Criterio43_CA_039_43` |

## 5. Contrato
| ID | Método y ruta | Quién | Entrada | Respuestas |
|---|---|---|---|---|
| USR-03 | `POST /api/v1/me/cambio-numero` | persona con sesión (cliente o técnico) | Cuerpo: celularNuevo (E.164 de México) | 204; 400; 401; 409 (el número ya pertenece a otra cuenta); 429 |
| USR-04 | `POST /api/v1/me/cambio-numero/confirmar` | persona con sesión (cliente o técnico) | Cuerpo: firebaseIdToken (del número nuevo) | 200; 400; 401; 409 (el número ya pertenece a otra cuenta); 429 |
| USR-05 | `POST /api/v1/recuperacion-acceso` | cualquier persona, sin sesión | Cuerpo: firebaseIdToken (del número nuevo), celularAnterior, tipo (tecnico/cliente) | 202; 400; 429 |
| USR-06 | `POST /api/v1/me/exportaciones` | persona con sesión (cliente o técnico) | Ninguno | 202; 401; 409 (ya hay una en curso); 429 |
| USR-07 | `GET /api/v1/me/consentimientos` | persona con sesión (cliente o técnico) | Ninguno | 200; 401 |
| USR-08 | `PUT /api/v1/me/consentimientos` | persona con sesión (cliente o técnico) | Cuerpo: tipo, vigente | 200; 400; 401 |
| USR-09 | `GET /api/v1/me/pendientes` | persona con sesión (cliente o técnico) | Ninguno | 200; 401 |
| USR-10 | `POST /api/v1/me/eliminacion` | persona con sesión (cliente o técnico) | Cuerpo: confirmacion (el texto ELIMINAR), firebaseIdToken si la sesión tiene más de 24 horas, motivo opcional | 202; 400; 401; 409 (ya está programada o hay una visita en curso); 429 |
| USR-11 | `POST /api/v1/me/eliminacion/cancelar` | persona con sesión (cliente o técnico) | Ninguno | 200; 401; 409 |

**Filtros, orden, paginación y caché**

| ID | Filtros y orden | Paginación | Caché |
|---|---|---|---|
| USR-03 | No aplica | No | No |
| USR-04 | No aplica | No | No |
| USR-05 | No aplica | No | No |
| USR-06 | No aplica | No | No |
| USR-07 | No aplica | No | No |
| USR-08 | No aplica | No | No |
| USR-09 | No aplica | No | No |
| USR-10 | No aplica | No | No |
| USR-11 | No aplica | No | No |

**Códigos de error de negocio**

| ID | Estado | Código | Cuándo |
|---|---|---|---|
| USR-03 | 409 | `phone_already_registered` | el número nuevo ya pertenece a otra cuenta |
| USR-06 | 409 | `export_in_progress` | ya hay una exportación en curso |
| USR-10 | 409 | `deletion_not_allowed` | la eliminación ya está programada o hay una visita en curso |
| USR-11 | 409 | `no_deletion_scheduled` | no hay una eliminación programada que cancelar |


**Códigos de error:** los de forma salen como 422 con `errors` por campo y los de sesión y límite como 401 y 429; los conflictos de negocio llevan un código en inglés y snake_case que se fija al implementar y se agrega al catálogo.

## 6. Modelo de datos
**Colección `usuarios`.** Guarda la cuenta de cada persona que usa Knock. Una sola cuenta sirve para ser cliente y para ser técnico: si la persona se registra como técnico, su perfil de técnico vive en la colección tecnicos del servicio de Mercado y aquí solo queda la marca de que es técnico. Es la colección más consultada, porque todas las peticiones con sesión empiezan identificando a la persona. No existe una tabla de…

| Campo | Tipo | Obligatorio | Reglas y validaciones | Índice |
|---|---|---|---|---|
| _id | ObjectId | Sí | Lo genera la base | Llave primaria |
| celularCifrado | Texto | Sí | Cifrado con AES-256-GCM y llave de Key Vault (nonce de 12 bytes). Nunca se registra ni se devuelve en una res… | No |
| celularHash | Texto | Sí | HMAC-SHA256 del celular de 10 dígitos (sin +52) con llave de Key Vault. Único: un celular corresponde a una s… | Único |
| sub | Texto | Sí | UUID v8 derivado con SHA-256 del uid de Firebase (TT-API-12). No cambia. Único. El uid no se guarda | Único |
| perfilCompleto | Booleano | Sí | Por defecto falso; pasa a verdadero cuando existe el nombre (USR-02) | No |
| nombre | Texto | No | Opcional al crear la cuenta; se pide al completar el perfil (USR-02). De 2 a 80 caracteres: letras (con acent… | No |
| fotoUrl | Texto | No | Foto reducida a 320 px. Solo se acepta una dirección de nuestro almacenamiento o CDN. Si no hay, la app muest… | No |
| colonia | Texto | No | Debe existir en la colección colonias | No |
| codigoPostal | Texto | No | 5 dígitos | No |
| esTecnico | Booleano | Sí | Por defecto falso | No |
| consentimientos | Lista de documentos | Sí | Al crear la cuenta se guardan dos: aviso_privacidad y terminos, cada uno con su versión vigente. El consentim… | No |
| estado | Texto | Sí | Solo estos valores | Compuesto con eliminarEn |
| eliminarEn | Fecha y hora UTC | No | Se borra si la persona cancela la eliminación | Sí (para el proceso de borrado) |
| creadoEn | Fecha y hora UTC | Sí | Lo asigna el servidor | No |
| actualizadoEn | Fecha y hora UTC | Sí | Lo asigna el servidor | No |

| Tipo | Campos | Para qué sirve |
|---|---|---|
| Llave principal | _id | Identifica de forma única cada documento. La genera la base de datos |
| Único | celularHash | Que un celular corresponda a una sola cuenta y buscarlo al iniciar sesión sin descifrarlo |
| Único | sub | Encontrar la cuenta a partir del token y evitar dos cuentas con el mismo sub |
| Compuesto | estado + eliminarEn | Que el proceso de fondo encuentre las cuentas cuyos 7 días de gracia ya vencieron |

**Colección `recuperaciones` (nueva, Identidad).** Un documento por caso: `usuarioId` (si existe), `celularNuevoProtegido` (mismo protegido que `usuarios`), `tipo` (`tecnico` o `cliente`), `estado` (`pendiente`, `aprobada`, `rechazada`, `vencida`), `decididaPor`, `creadoEn` y `actualizadoEn`. Índice `{ estado, creadoEn }` y TTL de 90 días sobre `actualizadoEn` para los cerrados.

## 7. Arquitectura y componentes
- Proyecto `Knock.Identity.Api`, módulo `Account` con las capas del estilo de la spec 002: `Controllers`, `Dtos`, `Validators`, `Services`, `Data` y `Hosting`.
- Cada ruta recibe sus parámetros en objetos tipados con validador registrado, nunca como `string` suelto, y consulta con filtros por el `sub` del token.
- Las rutas bajo `/admin` usan la política de rol de la spec 033 y no están disponibles sin la sesión del panel.
- La caché, la paginación por cursor y los límites usan las piezas de las specs 009 y 010.
- El contrato se publica en OpenAPI y en `docs/endpoints.md`; los límites, en `docs/rate-limit-matrix.md`.

## 8. Dependencias
- Spec 015 de este repositorio.
- Spec 016 de este repositorio.
- Spec 017 de este repositorio.
- Spec 018 de este repositorio.
- Spec 025 de este repositorio.
- Specs 002, 003, 009, 010 y 011 (estilo, bases de datos, seguridad, caché y registros).
- Frontend: spec 029 consume este contrato.
- **Prerrequisitos que hoy no existen (trabajo pendiente, no capacidades implementadas):**
  - Rutas internas con el token de la spec 037: sus claves `avisos-key-*` y el secreto nuevo `interno-key-identity` (Identidad firma, Mercado verifica) en Key Vault y Terraform (hoy no implementados ni creados)
  - Contenedor privado `exportaciones` en la cuenta de almacenamiento privada de la spec 025 (hoy no existe en Terraform)
  - Ejecutor de tareas y bandeja de salida de la spec 054 (hoy no implementados)
  - Cola del panel de la spec 053 y panel de la spec 033 (hoy no implementados)

## 9. Amenazas y controles
| Amenaza | Control | Casos que lo prueban |
|---|---|---|
| Acceso a datos de otra persona (IDOR) | Toda consulta y escritura filtra por el `sub` del token; ajeno responde 403 o 404 | CA-40 |
| Asignación masiva o identificador ajeno en el cuerpo | El DTO no acepta identificadores de persona; se ignoran | CA-40 |
| Inyección en filtros y parámetros | Parámetros tipados con validador; nada se concatena en consultas | CA-03 a CA-04, CA-08 a CA-09, CA-12 a CA-13, CA-21 a CA-22, CA-27 a CA-28 |
| Ruta sin sesión | JWT obligatorio salvo las públicas | CA-02, CA-07, CA-15, CA-18, CA-20, CA-24, CA-26, CA-31 |
| Abuso por repetición o cuerpos grandes | Límite de peticiones, `Retry-After` y tope de cuerpo | CA-42 |
| Datos personales en registros y errores | Registros sin datos personales; ProblemDetails sin valores | CA-41 |
| Duplicados por reintento | Regla de estado o índice único, sin `Idempotency-Key` | CA-43 |

## 10. Plan de pruebas
Las pruebas citan el caso como `CA_039_NN` en el nombre (para `python scripts/sdd_lint.py --trace 039`).

| Tipo | ¿Aplica? | Qué se prueba / herramienta |
|---|---|---|
| Unitarias | Sí | Validadores, reglas de estado y cálculos del dominio |
| Integración | Sí | Cada ruta con la base real en contenedor (Testcontainers) y `MarketApiFactory`/fábrica del servicio |
| Seguridad negativa | Sí | 401, 403/404, 422, 413 y 429 (CA-02 a CA-04, CA-07 a CA-09, CA-12 a CA-13, CA-15, CA-18, CA-20 a CA-22, CA-24, CA-26 a CA-28, CA-31, CA-40, CA-42) |
| Base de datos | Sí | Índices y reglas de cada colección de §6 |
| Contrato | Sí | OpenAPI regenerado y comparado con `contracts/` |
| Mutación | Sí | Meta del módulo según la spec 008 |
| Rendimiento | No aplica | Sin ruta crítica; se mide solo si la spec 034 lo pide |

## 11. Escenarios
- **Cambio de número:** la persona pide el cambio → Firebase le manda el SMS al número nuevo → lo verifica y confirma el cambio → se cierran sus otras sesiones y el número anterior recibe el aviso.
- **Eliminar cuenta:** la persona ve sus pendientes → confirma con el código → la cuenta queda programada para 7 días → si se arrepiente, la cancela desde Perfil.
- **Exportar datos:** la persona pide su exportación → recibe un aviso cuando está lista → descarga el archivo con un enlace de 24 horas.

## 12. Definición de terminado
- Los criterios de aceptación están cubiertos por pruebas en verde y `sdd_lint --trace 039` sin faltantes.
- El CI en verde, un par revisó el cambio y `Memoria.md` al día.
- OpenAPI, `docs/endpoints.md` y `docs/rate-limit-matrix.md` actualizados.

## 13. Decisiones
- La paginación, la caché y los roles de cada ruta salen de la hoja de cada colección del Excel de endpoints (revisión 2026-11-02).
- Las rutas de la persona viven bajo `/me` o por identificador con dueño verificado; las del personal interno, bajo `/admin`.

## 14. Decisiones tomadas sin consulta
- **D-01:** Se toma el Excel de endpoints como fuente del contrato porque es el insumo acordado para las specs; cualquier diferencia con las specs 020 a 038 se resuelve a favor de la spec numerada.
- **D-02:** Los conflictos de negocio llevan códigos en inglés y snake_case (los de §5 y, si falta alguno, los que se fijen al implementar), siguiendo la convención de errores de la spec 002.
- **D-03:** No se usa `Idempotency-Key`, aunque el Excel lo menciona en creaciones.
- **D-04:** El cambio de número usa Firebase, que ya está en el proyecto con facturación activa: es la única forma de que el SMS salga de un proveedor que el backend no tiene que operar. USR-03 solo comprueba disponibilidad para no gastar SMS.
- **D-05:** Se deja de avisar por SMS al número anterior (el backend no envía SMS y contratar otro proveedor no aporta lo suficiente); en su lugar se avisa a las demás sesiones y se cierran.
- **D-06:** La recuperación de acceso se resuelve con un caso en la cola del panel (spec 053): reutiliza la cola y los permisos que ya existen y no obliga a crear un proceso de soporte aparte.
- **D-07:** La eliminación nunca queda bloqueada por citas, salvo una visita en curso: se avisa y se cancelan con aviso, para que una persona pueda irse sin quedar atrapada y la otra parte sepa qué pasó.
- **D-08:** La exportación sale en un ZIP con un JSON por servicio, en un contenedor privado de la cuenta de la spec 025, con enlace de 24 horas: no agrega cuentas ni servicios nuevos.

**Correcciones de la revisión del 2026-11-13** (se conserva lo propuesto antes y se explica el cambio)
- **C-01:** Cambio de número: antes el backend pedía y validaba un código SMS (10 minutos, 5 intentos); ahora lo verifica Firebase y el backend valida el token. Motivo: la spec 015 fija que el SMS lo envía Firebase.
- **C-02:** Recuperación: antes «el cliente pasa a soporte» sin proceso; ahora hay un caso en la cola del panel con vencimiento a los 7 días.
- **C-03:** Eliminación: antes se cancelaba todo al ejecutarse; ahora se cancelan solicitudes y cotizaciones al programarla y se bloquea solo con una visita en curso.
- **C-04:** Exportación: antes sin destino definido; ahora ZIP en contenedor privado con enlace de 24 horas y tarea `PrepararExportacion`.

## 15. Riesgos y dudas abiertas
- Sin dudas abiertas: todas las decisiones de esta spec quedaron resueltas en el cierre del 2026-11-13.
- Dependencias: verificación por Firebase de la spec 015, cola del panel de la spec 053, rutas internas con el token de la spec 037 (H-1), contenedor privado `exportaciones` en la cuenta de almacenamiento de la spec 025 (H-2, tarea de infraestructura) y los plazos del aviso de privacidad (KNOCK-218).

## Nota de enmienda (2026-11-23, decisión de José)
- **Estado de esta enmienda:** aprobada por José Julián Hernández Hernández el 2026-11-24. La aprobación de abajo es la original; la firma de esta enmienda es la línea «Enmienda» de la sección Aprobación. El trabajo de código que pide queda en `task.md` como pendiente, **desbloqueada por la firma del 2026-11-24**.
- **R-22: el aviso «exportación lista» no lleva enlace.** El texto de R-22 («avisa a la persona con un enlace firmado de 24 horas») cambia: el catálogo de avisos de la spec 037 se mantiene de **texto fijo y sin enlace**. Cuando el ZIP está listo, Identidad entrega a `POST /api/v1/interno/avisos` el tipo nuevo `exportacion_lista` (spec 037, nota de enmienda del 2026-11-23; categoría `sistema`, sin rol) y la persona ve el aviso fijo en la app y en el teléfono. El enlace no viaja en el aviso, en la carga v1 ni en la colección `avisos`.
- **La app consulta la exportación al abrir el aviso.** No existe hoy un endpoint para eso (el contrato de la spec y `MeExportacionesController` solo tienen el `POST`), así que se define uno nuevo, **nombre propuesto** (José lo confirma al firmar): `GET /api/v1/me/exportaciones/ultima` (USR-06b), persona con sesión, solo la suya. Responde `200 { estado, enlace?, venceEn? }` con `estado` `en_preparacion`, `lista` o `vencida`; en `lista` genera en ese momento un enlace firmado de solo lectura de **24 horas** del ZIP (sigue vigente la regla de R-22 y el ciclo de vida de 7 días del contenedor `exportaciones`); `404 export_not_found` si la persona nunca pidió una. Sin caché (`Cache-Control: private, no-store`); el enlace no se registra ni se cachea; política de límite propia (valor propuesto, a validar). Dónde se guarda la referencia al último ZIP de la persona se fija al implementar.
- **Cambio en el puerto `IExportNotice`:** `NotifyReadyAsync(userId, link)` pasa a `NotifyReadyAsync(userId)` (sin enlace) y entrega `exportacion_lista` por la ruta interna con el permiso de Identidad; `PrepararExportacionHandler` deja de crear el enlace al terminar. El sustituto `UnavailableExportNotice` se conserva (falla cerrado) hasta que el emisor exista. `IExportStorage` real sigue dependiendo de Azure (hoy `UnavailableExportStorage` falla cerrado).
- **CA-35:** donde dice «recibe un aviso con un enlace de 24 horas» debe leerse «recibe un aviso fijo sin enlace y, al abrirlo, la app obtiene un enlace de 24 horas con `GET /api/v1/me/exportaciones/ultima`».
- Tarea: `task.md` T-15, desbloqueada por la firma del 2026-11-24 (pendiente de código). Requiere también el tipo `exportacion_lista` en la spec 037 (T-10 y el catálogo cerrado de `AvisoRules`).

## Nota de enmienda (2026-11-24, decisión de José, pendiente de firma)
- **Estado de esta enmienda:** **sin firmar**. Propuesta para validación de José Julián Hernández Hernández; no habilita nada por sí sola. El código ya está en un PR aparte (Nivel C) que se fusiona solo después de esta firma. La firma es la línea «Enmienda 2026-11-24» de la sección Aprobación.
- **R-22: qué lleva `mensajeria.json`.** El ZIP trae un JSON por servicio: `identidad.json`, `mercado.json` y `mensajeria.json`. `mensajeria.json` contiene **únicamente los mensajes que la persona escribió**, agrupados por conversación y con su rol en ella (`cliente` o `tecnico`): identificador del mensaje, texto (ya con el contacto ocultado, como se guardó), si se ocultó un contacto y fecha. **No** lleva los mensajes de la otra parte, ni su identificador, ni el `autorId`. Es coherente con «contiene solo datos propios».
- **Ruta interna de Mensajería.** Identidad lee esos datos con `GET /api/v1/interno/cuentas/{usuarioId}/exportacion` de Mensajería (la spec 054 R-15 la nombra `/api/v1/interno/exportacion`; se fija este nombre porque sigue el de Mercado, `/interno/cuentas/{usuarioId}/exportacion`). Token de servicio de la spec 037: emisor `knock-identity`, clave `avisos-key-identity`, `aud` `knock-notifications`, `exp` de 1 minuto, `permisos` con `exportacion` y el claim `usuarioId` igual al de la ruta; un token de otra persona, sin el permiso o de otro emisor responde 403 `service_not_allowed`. Fuera del gateway, sin caché. Si Mensajería no responde, la tarea falla y se reintenta: nunca se guarda un ZIP sin `mensajeria.json`.
- **Límites.** Hasta 1000 conversaciones por rol y 5000 mensajes propios por conversación; los mensajes ya vencen a los 180 días (spec 030, R-21). No hay índice nuevo: se usan los de conversaciones por `clienteId`/`tecnicoUsuarioId` y el de mensajes por conversación.
- **Sin cambio en Azure.** El `IExportStorage` real (contenedor `exportaciones`) sigue detrás del interruptor apagado y de Terraform; mientras tanto `GET /me/exportaciones/ultima` en estado `lista` responde 503.
- Tarea: `task.md` T-05 y T-11 (parte de Mensajería); `054` T-09 (ruta interna de exportación).

## Nota de enmienda (2026-11-26, rutas internas de la cuenta en Mercado)

- **Estado de esta enmienda:** propuesta **SIN FIRMA**; vale desde que se firma la línea «Enmienda 2026-11-26 (rutas internas)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Momento de redacción:** se redacta el 2026-11-26, **después** de que las rutas y su código existen (`docs/openapi.v1.json` de `origin/develop`). Solo describe lo que hay; no pide código.
- **Rutas de R-24 y R-25 en Mercado** (`InternalAccountController`). Las llama Identidad con su token de servicio: emisor `knock-identity`, `aud` `knock-market`, permiso `cuenta` y claim `usuarioId` igual al de la ruta (hasta 64 caracteres). Otra persona o una ruta que no coincide: `403 service_not_allowed`. El gateway no las publica. Respuestas con `Cache-Control: private, no-store`.

| Método y ruta | Qué hace | Respuestas |
|---|---|---|
| `GET /api/v1/interno/cuentas/{usuarioId}/pendientes` | R-24: visitas `confirmada` de la persona y cotizaciones `enviada` que hizo como técnico, con conteo total e identificadores (máximo 50 por grupo, los más recientes), y si tiene una visita `en_curso` | `200` `{ appointmentTotal, appointmentIds, quoteTotal, quoteIds, visitInProgress }`; `401`; `403` |
| `POST /api/v1/interno/cuentas/{usuarioId}/cancelaciones` | R-25: cierra sus solicitudes abiertas (motivo `account_deleted`) y retira sus cotizaciones pendientes | `204`; `401`; `403` |
| `POST /api/v1/interno/cuentas/{usuarioId}/eliminada` | R-25, evento `CuentaEliminada`: cancela como tardías las visitas `confirmada`, repite las cancelaciones y anonimiza sus datos y su perfil de técnico (sobre las opiniones, ver abajo) | `202`; `401`; `403`; repetir no cambia nada |

- `GET /api/v1/interno/cuentas/{usuarioId}/exportacion` **ya está nombrada** en la nota del 2026-11-24 (R-22) para Mensajería y Mercado; esta enmienda no la repite ni la cambia.
- **CA-E01:** Dado un token sin el permiso `cuenta` o con un `usuarioId` distinto del de la ruta, cuando llama cualquiera de las tres rutas, entonces no se lee ni cambia nada y responde `403` (sin token válido, `401`).
- Cubierto hoy por `tests/IntegrationTest/Requests/Spec039MercadoCuentaTests.cs` (no se ejecutó al redactar).
- **Decisión pendiente:** `eliminada` no anonimiza opiniones: la única implementación encontrada del puerto `IOpinionAnonymizer` es la vacía (`NoOpinionsToAnonymize`). Confirmar si falta código o si lo cubre otra spec.
- **Decisión pendiente:** en `sprint-05` no se encontró en Mensajería la ruta `exportacion` que fija la nota del 2026-11-24 (tampoco está en `docs/openapi.messaging.v1.json` de `origin/develop`); confirmar en qué PR está.

## Nota de enmienda (2026-12-01, sin comparación de selfie)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-01 (sin comparación de selfie)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** decisión de José del 2026-12-01 (B7): revisar la finalidad y la seguridad de la selfie al cambiar o recuperar el número y no presentar como validación algo que no existe.
- **Análisis.** (a) **Cambio de número** (USR-03 y USR-04, R-20): la persona ya tiene sesión válida y prueba el control del número nuevo con el código SMS de Firebase; la spec nunca pidió selfie. La pantalla de la maqueta muestra un paso «Comparar con mi selfie validada» que no llama a ninguna operación y simula el resultado. (b) **Recuperación** (USR-05, R-21): dice que el revisor ve «la comparación de selfie de la spec 025» si la persona es técnica verificada. Pero la spec 057 destruye las fotos de la verificación, incluida la selfie, al decidir o a los 7 días: no queda ninguna selfie validada con la cual comparar. Una comparación biométrica real exigiría conservar biometría (contradice la spec 057 y el aviso de privacidad) y un servicio de reconocimiento facial: fuera de alcance y con riesgo legal.
- **SEL-01:** R-21 se lee sin la frase «y, si es técnico verificado, la comparación de selfie de la spec 025». El revisor decide con los datos que ya conoce (nombre, colonia, fecha de la última solicitud) y, si la persona es técnica, con su estado de verificación y la fecha en que se verificó; nunca con fotos ni biometría.
- **SEL-03 · Garantías de la recuperación (pedido de José del 2026-12-01).** Ya existen: control del número nuevo por SMS de Firebase; 3 intentos por hora por IP y por número; respuesta 202 idéntica exista o no la cuenta; revisión humana en el panel con doble factor y auditoría; ningún dato cambia hasta aprobarse; vencimiento a los 7 días; al aprobar se cierran todas las sesiones. Se agregan: (a) al crearse un caso, la cuenta recibe un aviso de seguridad `recuperacion_solicitada` (categoría `seguridad`, no apagable, texto fijo sin el número nuevo) en la app y por push si tiene dispositivos; (b) el revisor ve si la cuenta tiene **actividad reciente** (sí o no, sin fechas ni dispositivos). **Actividad reciente** = al menos una sesión no revocada ni vencida de la cuenta con `ultimaActividad` (spec 018) dentro de los 7 días anteriores a la creación del caso; (c) con actividad reciente, la aprobación no surte efecto hasta 24 horas después de creado el caso (se aprueba y queda `aprobada_en_espera`; una tarea programada de la spec 054 la ejecuta al cumplirse el plazo). El titular puede rechazar el caso desde el aviso con su sesión (`POST /api/v1/me/recuperaciones/{id}/rechazo`, nueva, 204) mientras esté `pendiente` o `aprobada_en_espera`; el caso pasa a `rechazado_por_titular`, **la recuperación queda invalidada** (no se ejecuta ni puede volver a aprobarse; un nuevo intento crea un caso nuevo) y queda el registro `recuperacion_rechazada_por_titular` en `panel_auditoria`. Un caso ya ejecutado o vencido responde 409 `recovery_not_pending`.
- **CA-E03:** Dado un caso de recuperación de una cuenta con sesión reciente, cuando se crea, entonces la cuenta recibe `recuperacion_solicitada` y el panel ve «sesión reciente: sí».
- **CA-E04:** Dado ese caso aprobado antes de 24 horas, cuando se intenta ejecutar, entonces queda `aprobada_en_espera` y el número no cambia hasta cumplir las 24 horas.
- **CA-E04a:** Dado un caso `pendiente` o `aprobada_en_espera`, cuando el titular lo rechaza, entonces queda `rechazado_por_titular`, la tarea programada no cambia el número al cumplirse el plazo, el panel ya no puede aprobarlo (409) y hay un registro `recuperacion_rechazada_por_titular`.
- **CA-E04b:** Dada una cuenta cuya única sesión tuvo actividad hace 8 días, cuando se crea un caso, entonces el revisor ve «actividad reciente: no» y la aprobación surte efecto de inmediato.
- **CA-E05:** Dado un tercero sin sesión de esa cuenta, cuando llama `POST /api/v1/me/recuperaciones/{id}/rechazo`, entonces responde 401 o 404 sin revelar el caso.
- **SEL-02:** Ni el cambio de número ni la recuperación piden, guardan o comparan una selfie. El único cambio de contrato es la ruta de rechazo de SEL-03.
- **CA-E01:** Dado un caso de recuperación de una persona técnica verificada, cuando el revisor lo abre en el panel, entonces ve el estado y la fecha de su verificación y ninguna foto.
- **CA-E02:** Dado el contrato publicado, cuando se revisan `POST /api/v1/me/cambio-numero`, `/confirmar` y `POST /api/v1/recuperacion-acceso`, entonces ninguno acepta ni devuelve imágenes.
- **No cambia:** la comprobación por SMS del número nuevo, los límites ni el cierre de sesiones.

## Nota de enmienda (2026-12-01, eliminar ahora y verificación)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-01 (eliminar ahora y verificación)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** decisión de José del 2026-12-02: además de la baja con 7 días de gracia (R-25, que se conserva), la persona puede **eliminar su cuenta de inmediato y de forma definitiva**, y la eliminación solo se da por completa cuando cada servicio confirma que borró sus datos y archivos. Hoy Identidad marca la cuenta como eliminada antes de saber si Mercado terminó, Mensajería no participa y un reenvío fallido tras 5 intentos queda sin atender.
- **ELI-01 · Eliminar ahora (nuevo, `POST /api/v1/me/eliminacion/inmediata`):** exige sesión, el mismo texto de confirmación `ELIMINAR` y la misma re-autenticación de R-25 (`firebaseIdToken` si la sesión tiene más de 24 horas); `motivo` opcional de hasta 200 caracteres. Con una visita `en_curso` responde 409 `deletion_not_allowed`. Responde `202 { estado: "eliminando" }`. Ejecuta de inmediato lo que R-25 ejecuta al vencer la gracia: cancela las solicitudes abiertas y retira las cotizaciones, cancela las visitas `confirmada` como cancelación tardía, avisando a la otra parte (ELI-04), borra los datos personales, direcciones, fotos y archivos, anonimiza las opiniones y cierra todas las sesiones y borra los dispositivos de notificaciones. Una baja programada se convierte en inmediata sin reiniciar nada; no se puede cancelar una inmediata. Repetir la llamada es idempotente (202 con el estado actual).
- **ELI-02 · Confirmación por servicio:** Identidad guarda un registro de la eliminación (`eliminaciones`) con el estado de cada servicio (`identidad`, `mercado`, `mensajeria`: `pendiente` o `confirmado`, intentos y fecha del último intento). Cada servicio, al terminar de borrar, responde su entrega interna y **además** expone `GET /api/v1/interno/cuentas/{usuarioId}/eliminacion/verificacion` (token de servicio) que devuelve `{ pendiente: false }` solo si ya no quedan datos personales ni archivos de esa persona (cuenta, perfil, direcciones, solicitudes y cotizaciones con texto, opiniones con texto, archivos en el almacenamiento, dispositivos, avisos, preferencias, mensajes en claro). Identidad marca un servicio `confirmado` únicamente tras esa verificación. La eliminación pasa de `eliminando` a `eliminada` cuando los tres están confirmados; mientras falte alguno, **no se informa como completada** (`GET /me/pendientes` ya no aplica porque no hay sesión: el estado se consulta con la herramienta interna y se registra).
- **ELI-03 · Reintentos persistentes:** una tarea programada de Identidad (`VerificarEliminaciones`, spec 054, cada 15 minutos) reenvía el evento `CuentaEliminada` a los servicios pendientes, con la política de reintentos de la bandeja, sin límite de intentos mientras la cuenta siga `eliminando` (la espera crece hasta 1 hora). A las 24 horas con algún servicio pendiente deja un registro de nivel `Error` con el servicio y el número de intentos (sin datos personales) para la alerta de la spec 011. Todo es idempotente.
- **ELI-04 · Personas afectadas:** al ejecutarse la eliminación (inmediata o al vencer la gracia), la contraparte de cada solicitud, cotización, visita o conversación recibe un aviso de **texto fijo**, sin nombre ni datos de la persona eliminada: `cuenta_no_disponible` («Esta cuenta ya no está disponible»); si quien se elimina es técnico, el cliente recibe `tecnico_no_disponible` («El técnico ya no está disponible»). Las solicitudes y cotizaciones quedan cerradas, las visitas confirmadas canceladas y las conversaciones en solo lectura con la leyenda «Esta persona ya no está disponible» (spec 030, enmienda del 2026-12-02). Los avisos son de la categoría `sistema` y no se apagan.
- **ELI-05 · Qué se conserva (solo lo mínimo con justificación escrita):** lo que ya fijan las enmiendas del 2026-11-29 (historial de Mercado 365 días sin texto libre, mensajes 180 días, reportes decididos 730 días, estrellas de opiniones anonimizadas, huella de CURP 365 días). La eliminación inmediata no acorta esos plazos.
- **ELI-06 · Firebase:** el registro del número en Firebase Authentication lo gestiona Firebase (Google) y esta spec no lo borra; la eliminación de Knock deja la cuenta inutilizable (sin celular ni sesiones) y el aviso de privacidad ya lo informa.
- **CA-E01:** Dada una cuenta sin visita en curso, cuando confirma con `ELIMINAR`, entonces responde 202 `eliminando`, no puede iniciar sesión y sus sesiones y dispositivos desaparecen.
- **CA-E02:** Dada una eliminación en la que Mercado no respondió, cuando pasa el tiempo, entonces sigue `eliminando`, se reenvía hasta confirmar y solo pasa a `eliminada` cuando Identidad, Mercado y Mensajería confirman por su verificación.
- **CA-E03:** Dado un servicio con datos de la persona aún presentes, cuando se consulta su verificación, entonces responde `pendiente: true` y la eliminación no se completa.
- **CA-E04:** Dada una persona con solicitudes, cotizaciones, visitas y una conversación con otra, cuando se elimina, entonces la otra recibe el aviso de texto fijo, sus solicitudes quedan cerradas y la conversación en solo lectura.
- **CA-E05:** Dado cualquier registro tras eliminar, cuando se inspecciona, entonces no contiene el celular, el nombre ni el texto de la persona.
- **CA-E06:** Dada la llamada repetida de `eliminacion/inmediata`, cuando se envía dos veces, entonces la segunda responde 202 sin duplicar avisos ni borrados.
- **Decisiones tomadas sin consulta:** (1) la verificación la hace cada servicio con una ruta interna propia, sin tocar la base de otro; (2) la eliminación inmediata ejecuta primero y confirma después, en lugar de esperar a todos antes de borrar; (3) la contraparte recibe un aviso en lugar de un correo.
- **No cambia:** la baja con 7 días de gracia ni su cancelación.

## Nota de enmienda (2026-12-01, borrado en Firebase Authentication)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-01 (borrado en Firebase Authentication)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** decisión de José del 2026-12-02: la eliminación definitiva incluye el registro de la persona en Firebase Authentication. **Sustituye ELI-06** de la enmienda «eliminar ahora y verificación».
- **FIR-01 · Qué se borra:** al ejecutar una eliminación completa (inmediata o al vencer la gracia), Identidad borra el usuario de Firebase Authentication del proyecto de Knock con el SDK de administración (`FirebaseAdmin`, paquete que Identidad ya usa para validar tokens). **Quien solo elimina su perfil de técnico (spec 046) conserva su usuario de Firebase y su acceso como cliente.**
- **FIR-02 · Cómo se ubica:** Identidad no guarda el UID de Firebase (el `sub` se deriva de él y no se puede invertir). Por eso el borrado se hace **antes** de borrar el celular: Identidad descifra el celular de la cuenta, busca al usuario por número (`GetUserByPhoneNumberAsync`) y lo borra por UID (`DeleteUserAsync`). Si Firebase responde que el usuario no existe, se considera borrado (idempotente). El celular cifrado de la cuenta **solo se borra después** de confirmar el borrado en Firebase; mientras tanto la cuenta está `eliminando` e inutilizable (sin sesiones, sin inicio de sesión posible).
- **FIR-03 · Confirmación y reintentos:** el borrado en Firebase es una condición más del servicio `identidad` en la confirmación por servicio (ELI-02): `identidad` no pasa a `confirmado` hasta que Firebase confirme y el celular se haya borrado. Un fallo (red, cuota, 5xx) deja la cuenta `eliminando` y la tarea `VerificarEliminaciones` (spec 054) lo reintenta. Un 403 de Firebase (permiso insuficiente) se registra como `Error` con el código, sin credenciales ni datos personales, y no se descarta.
- **FIR-04 · Credencial:** la cuenta de servicio de Firebase Admin que ya usa Mensajería para FCM (`fcm-service-account` en Key Vault) se entrega a Identidad como secreto de la Container App (variable `Firebase__ServiceAccount`, del mismo secreto de Key Vault, sin copias ni valores en el repositorio ni en los registros). Es una variable de configuración nueva en Terraform (`enable_firebase_user_deletion`, apagada por omisión) que solo agrega la referencia al secreto y el permiso de lectura sobre ese secreto; sin ella, la eliminación completa responde 503 `firebase_unavailable` antes de borrar nada (falla cerrado). La cuenta de servicio necesita permiso para administrar usuarios de Firebase Authentication (rol «Firebase Authentication Admin», incluido en el rol predeterminado de Firebase Admin SDK).
- **FIR-05 · Registros:** ningún registro, evento ni auditoría lleva el celular ni el UID; solo `usuarioId`, el resultado y el código de error.
- **FIR-06 · Aviso de privacidad (1.2):** agrega que al eliminar la cuenta también se elimina el registro de autenticación en Firebase (Google). La página `/eliminar-cuenta/` lo menciona.
- **CA-E07:** Dada una cuenta con usuario en Firebase, cuando se elimina por completo, entonces el usuario de Firebase ya no existe, el celular cifrado se borró después de ese paso y la eliminación no se completa antes.
- **CA-E08:** Dado un fallo de Firebase, cuando corre la tarea, entonces la cuenta sigue `eliminando`, conserva su celular cifrado hasta lograrlo y se reintenta.
- **CA-E09:** Dado un usuario que ya no existe en Firebase, cuando se reintenta, entonces el paso se da por hecho sin error.
- **CA-E10:** Dado quien elimina solo su perfil de técnico, cuando termina, entonces su usuario de Firebase sigue existiendo y puede iniciar sesión como cliente.
- **CA-E11:** Dado `enable_firebase_user_deletion` apagado, cuando se pide una eliminación completa, entonces responde 503 `firebase_unavailable` y no borra nada.
- **Decisiones tomadas sin consulta:** reutilizar la misma cuenta de servicio de FCM en lugar de crear otra (alternativa: una cuenta propia con el rol mínimo de administrador de usuarios, que exige crear y rotar otra llave).
- **No cambia:** la baja con 7 días ni la eliminación del perfil de técnico.

## Nota de enmienda (2026-12-01, UID exacto de Firebase)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-01 (UID exacto de Firebase)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** José confirmó el 2026-12-02 que la cuenta de servicio de Firebase tiene los roles necesarios y pidió que el borrado se ligue **al UID exacto** de la persona, para que un número reasignado nunca borre a otra cuenta. **Sustituye FIR-02 y la parte de búsqueda por celular de FIR-03** de la enmienda «borrado en Firebase Authentication».
- **UID-01 · Guardar el UID:** Identidad guarda en la cuenta los UID de Firebase (`firebaseUids`, hasta 5, cifrados con el cifrado de campos que ya usa) de los ID tokens que **verifica**: en el registro y el inicio de sesión (`POST /auth/firebase`), en el cambio de número (`/me/cambio-numero/confirmar`, que agrega el UID del número nuevo sin quitar el anterior), al aprobarse una recuperación de acceso y en la re-autenticación de la eliminación. Un UID repetido no se vuelve a agregar. Ningún registro ni evento lo lleva.
- **UID-02 · Borrar por UID, nunca por celular:** la eliminación completa llama `DeleteUserAsync(uid)` para **cada UID guardado**. Un usuario que ya no existe en Firebase se da por borrado. El celular de la cuenta no se usa para decidir qué usuario de Firebase borrar, de modo que un número reasignado a otra persona no puede provocar el borrado de otra cuenta. Los reintentos usan siempre los mismos UID.
- **UID-03 · Cuentas anteriores sin UID guardado:** como el `sub` se deriva del UID de la primera entrada (`UserIdDerivation.Derive`), único camino permitido: buscar por celular (`GetUserByPhoneNumberAsync`) y borrar **solo si `Derive(uid)` coincide con el `sub` de la cuenta**. Si no coincide (número reasignado, cambio de número anterior a esta enmienda), no se borra nada: se deja el registro `firebase_sin_coincidencia` (nivel `Warning`, solo `usuarioId`), el paso se da por resuelto para no bloquear la eliminación y la revisión queda para soporte.
- **UID-04 · «Eliminar ahora» y el UID:** si la solicitud trae `firebaseIdToken`, su UID verificado se agrega a la cuenta antes de ejecutar la eliminación (solo si ya estaba guardado o si `Derive(uid)` coincide con el `sub`).
- **UID-05 · Solo el perfil de técnico:** no se toca ningún UID ni usuario de Firebase (spec 046).
- **UID-06 · Qué se conserva:** los UID guardados se borran con la cuenta en el mismo paso en que se borra el celular, después de confirmar Firebase.
- **UID-07 · Aviso de privacidad (1.2):** agrega que Knock guarda el identificador de autenticación de Firebase de la cuenta mientras exista, para poder eliminarlo, y lo borra con ella.
- **CA-E12:** Dada una cuenta cuyo número fue reasignado a otro usuario de Firebase, cuando se elimina, entonces el usuario nuevo no se borra.
- **CA-E13:** Dada una cuenta con UID guardado, cuando se elimina aunque el celular ya no coincida, entonces se borra ese UID y los reintentos usan el mismo.
- **CA-E14:** Dada una cuenta anterior sin UID, cuando el celular da un usuario cuyo `Derive` coincide con el `sub`, entonces se borra; si no coincide, no se borra nada y queda `firebase_sin_coincidencia`.
- **CA-E15:** Dado un cambio de número, cuando se confirma, entonces la cuenta conserva el UID anterior y agrega el nuevo.
- **CA-E16:** Dado cualquier registro o evento, cuando se inspecciona, entonces no contiene un UID de Firebase.
- **No cambia:** la baja con 7 días, la confirmación por servicio ni FIR-01, FIR-04 y FIR-05.

## Nota de enmienda (2026-12-01, umbral de UID)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-01 (umbral de UID)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** José pidió el 2026-12-02 que el límite de cinco UID no pierda identificadores pendientes de borrar ni deje usuarios de Firebase huérfanos. **Sustituye la frase «hasta 5» de UID-01** de la enmienda «UID exacto de Firebase».
- **UMB-01 · Cinco es un umbral de limpieza, no un tope:** Identidad conserva **todos** los UID de Firebase de la cuenta. Al agregar uno nuevo con cinco o más guardados, primero consulta a Firebase (`GetUserAsync`) por los guardados y **solo descarta los que Firebase confirma que ya no existen**. Si todos siguen existiendo, el UID nuevo se guarda igual.
- **UMB-02 · Tope de seguridad de 20:** con 20 UID guardados que siguen existiendo, no se descarta ninguno ni se rechaza el inicio de sesión: se registra un `Warning` (`firebase_uids_en_tope`, solo `usuarioId`) y se **sigue conservando** el UID nuevo. El tope solo marca cuándo avisar; nunca se pierde un identificador vigente.
- **UMB-03 · Eliminación:** la eliminación completa borra **todos** los UID guardados, también los que excedan el umbral, y no se completa hasta que Firebase confirme cada uno (o que ya no existe).
- **UMB-04 · Fallo de Firebase al podar:** si la consulta falla, no se descarta nada y se guarda el UID nuevo; la poda se reintenta en el siguiente inicio de sesión.
- **CA-E17:** Dada una cuenta con seis UID vigentes en Firebase, cuando inicia sesión con uno nuevo, entonces se conservan los siete y la eliminación los borra todos.
- **CA-E18:** Dada una cuenta con cinco UID de los que dos ya no existen en Firebase, cuando inicia sesión con uno nuevo, entonces se descartan solo esos dos.
- **CA-E19:** Dada una cuenta con 20 UID vigentes, cuando inicia sesión con uno nuevo, entonces se guarda el nuevo, no se descarta ninguno y queda el `Warning`.
- **CA-E20:** Dado un fallo de Firebase al podar, cuando se guarda el UID nuevo, entonces no se descarta ninguno.
- **No cambia:** el resto de la enmienda «UID exacto de Firebase».

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-14
- [x] Enmienda 2026-11-23 — nombre: José Julián Hernández Hernández fecha: 2026-11-24
- [x] Enmienda 2026-11-24 — nombre: José Julián Hernández Hernández fecha: 2026-11-26
- [x] Sin conflicto con la constitución
- [x] Enmienda 2026-11-26 (rutas internas) — nombre: José Julián Hernández Hernández fecha: 2026-11-29
- [x] Enmienda 2026-12-01 (sin comparación de selfie) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- [x] Enmienda 2026-12-01 (eliminar ahora y verificación) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- [x] Enmienda 2026-12-01 (borrado en Firebase Authentication) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- [x] Enmienda 2026-12-01 (UID exacto de Firebase) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- [x] Enmienda 2026-12-01 (umbral de UID) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
