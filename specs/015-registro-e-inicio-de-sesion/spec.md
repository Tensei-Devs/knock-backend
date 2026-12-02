# Spec 015 — Registro e inicio de sesión

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`
> **Servicio:** Identidad y confianza · **Endpoints del Excel:** SES-01 (`POST /api/v1/auth/firebase`) · **Colecciones:** `usuarios`, `sesiones`
> **Alineada con:** HU-001 (KNOCK-43) y TT-API-12 (KNOCK-187) del repositorio histórico del equipo, ya aprobadas. Donde difieren, aquí manda lo decidido en ellas (ver sección 8).

## 1. Objetivo
Permitir que una persona entre a Knock con su celular: el teléfono verifica el número con Firebase (código SMS) y el backend cambia esa prueba por una sesión propia. La primera vez que entra, la misma operación crea su cuenta. Es el endpoint de **registro y login** que pide la evaluación de la segunda unidad.

## 2. Alcance
**Dentro**
- Validar el token de Firebase que manda la app.
- Crear la cuenta si el celular es nuevo (con la aceptación del aviso de privacidad y los términos) o reconocerla si ya existe.
- Crear la sesión del dispositivo: token de acceso (JWT de 15 minutos) y token de renovación (30 días, guardado solo como huella).
- Límite de 10 sesiones abiertas por cuenta.
- Comportamiento según el estado de la cuenta y los conflictos de identidad.

**Fuera**
- Renovar el token y cerrar sesión (spec 016).
- Listar y cerrar sesiones de otros dispositivos (spec 018).
- Completar el perfil con el nombre (spec 017), cambio de número y recuperación de acceso.
- Envío del SMS: lo hace Firebase en el teléfono, no el backend.
- Registro del técnico y verificación de identidad.

## 3. Requisitos
- **R-01:** `POST /api/v1/auth/firebase` es una ruta pública: el gateway la deja pasar sin token y le aplica el límite de peticiones por IP más estricto de la API (valor en configuración).
- **R-02:** El servicio valida el `firebaseIdToken` con las claves públicas de Google: firma, emisor y destinatario del proyecto Firebase de Knock, vencimiento, y que traiga el número de celular verificado. Sin eso responde 401 uniforme. El celular y el `uid` salen solo del token verificado; el cliente nunca los manda.
- **R-03:** El cuerpo lleva `firebaseIdToken` (1 a 4096 caracteres), `deviceId` (UUID de 36 caracteres que genera la app), `aceptaAviso` (debe ser `true`, en cada canje) y `dispositivo` (nombre del teléfono, máximo 80 caracteres). FluentValidation valida todo en la frontera; un cuerpo inválido responde 422 con `errors` por campo, sin repetir el valor enviado y sin llamar a Firebase ni a la base.
- **R-04:** El `sub` de la persona es un UUID v8 derivado con SHA-256 del `uid` de Firebase (TT-API-12); el `uid` no se guarda. Si no existe un `usuarios` con ese `sub`, se crea la cuenta en una sola transacción: `sub`, `celularCifrado` (AES-256-GCM) y `celularHash` (HMAC-SHA256, único), `estado = activa`, `esTecnico = false`, `perfilCompleto = false` y dos consentimientos (`aviso_privacidad` y `terminos`) con su versión vigente, fecha y `deviceId`. Responde **201** con `esNuevo = true`. Si ya existe, responde **200** con `esNuevo = false` y su `perfilCompleto`, sin tocar sus datos.
- **R-05:** La unicidad la garantizan los índices únicos de `usuarios.sub` y `usuarios.celularHash`: si varias peticiones crean la misma cuenta a la vez, una gana (201) y las demás se tratan como cuenta existente (200).
- **R-06:** Si el mismo celular llega con otro `uid` (otro `sub`), o el mismo `uid` con otro celular, se responde **409** con `code = account_conflict`, sin tokens, sin crear nada y sin revelar nada de la otra cuenta.
- **R-07:** Una cuenta `suspendida` recibe **403** con `code = account_suspended` y no se crea sesión. Una cuenta en `eliminacion_programada` sí inicia sesión; la app consulta su estado con `GET /me` (spec 017) para ofrecer cancelar la eliminación.
- **R-08:** Se crea un documento en `sesiones` por dispositivo con la huella (SHA-256) del token de renovación, `venceEn` a 30 días y `revocada = false`. El token de renovación es aleatorio de 256 bits y nunca se guarda en claro.
- **R-09:** El JWT de acceso dura 15 minutos, usa HMAC-SHA256 con la clave de Key Vault (spec 009) y lleva `sub` (el `usuarios.sub`), `sid` (id de la sesión) y `jti`.
- **R-10:** Una cuenta tiene como máximo 10 sesiones abiertas; al abrir la 11.ª se revoca la más antigua.
- **R-11:** La respuesta exitosa es `{ accessToken, refreshToken, esNuevo, perfilCompleto }`. Lleva `Cache-Control: no-store` y no se comprime (spec 010, R-09). Nunca incluye el celular, el `uid`, el hash ni la huella.
- **R-12:** Los registros no incluyen el celular, el `uid`, el token de Firebase, el JWT ni el token de renovación. Errores en ProblemDetails.
- **R-13:** El acceso al verificador de Firebase está detrás de una interfaz, para sustituirlo por un doble en las pruebas.

## 4. Criterios de aceptación
- **CA-01:** Dado un token válido de un celular nuevo y `aceptaAviso = true`, cuando se pide, entonces responde 201 con `esNuevo = true` y `perfilCompleto = false`, y existen la cuenta, sus dos consentimientos y la sesión.
- **CA-02:** Dado un token válido de un celular que ya tiene cuenta, cuando se pide, entonces responde 200 con `esNuevo = false` y no se crea otra cuenta ni otros consentimientos.
- **CA-03:** Dado un cuerpo sin `firebaseIdToken`, con `deviceId` que no es UUID o con `aceptaAviso` distinto de `true`, cuando se pide, entonces responde 422 con `errors` y no se llama a Firebase ni se crea nada.
- **CA-04:** Dado un token vencido, de otro proyecto, con otra firma o sin número, cuando se pide, entonces responde 401.
- **CA-05:** Dada una cuenta suspendida, cuando se pide, entonces responde 403 `account_suspended` sin tokens.
- **CA-06:** Dada una cuenta en eliminación programada, cuando se pide, entonces responde 200 y `GET /me` muestra `estado = eliminacion_programada`.
- **CA-07:** Dada una cuenta con 10 sesiones abiertas, cuando abre otra, entonces la más antigua queda revocada y siguen 10 abiertas.
- **CA-08:** Dadas ocho peticiones simultáneas con el mismo celular nuevo, cuando terminan, entonces hay exactamente un 201, siete 200 y una sola cuenta.
- **CA-09:** Dado el mismo celular con otro `uid`, o el mismo `uid` con otro celular, cuando se pide, entonces responde 409 `account_conflict` sin tokens ni documentos nuevos.
- **CA-10:** Dadas las respuestas y la base, cuando se inspeccionan, entonces `Cache-Control: no-store`, sin compresión, ningún celular en claro (en la base solo `celularCifrado` y `celularHash`) y solo la huella del token de renovación.
- **CA-11:** Dadas más peticiones que el límite desde una IP, cuando se pide, entonces responde 429.
- **CA-12:** Dado un registro de la operación, cuando se escribe, entonces no contiene celular, `uid` ni tokens.

## 5. Contrato
`POST /api/v1/auth/firebase` · público · cuerpo `{ firebaseIdToken, deviceId, aceptaAviso, dispositivo }` · respuestas 200, 201, 400, 401, 403, 409, 422, 429 (ProblemDetails con `code` en 403 y 409). Respuesta exitosa: `{ accessToken, refreshToken, esNuevo, perfilCompleto }`. Se publica en `docs/openapi.v1.json`; la interfaz del verificador de Firebase vive en el servicio, no en `Knock.Contracts`.

## 6. Amenazas y controles
| Amenaza | Control |
|---|---|
| Token de Firebase falsificado, reutilizado o de otro proyecto | Validación de firma, emisor, destinatario y vencimiento con las claves públicas de Google |
| Fuerza bruta o abuso de la ruta pública | Límite de peticiones por IP en el gateway, más estricto que el resto, y 429 |
| Crear muchas cuentas o sesiones | Límite por IP y máximo de 10 sesiones por cuenta |
| Robo de la base de datos | El celular se guarda cifrado y solo se busca por su hash; del token de renovación solo la huella |
| Suplantar o duplicar una cuenta con el mismo celular y otro `uid` | 409 `account_conflict` por los índices únicos de `sub` y `celularHash` |
| Enumerar celulares registrados | El 401 es genérico y el 409 no revela nada de la otra cuenta |
| Fuga de datos por los registros | Filtro de datos personales (spec 009) y no se registran tokens, celular ni `uid` |
| Clave de firma y llaves de cifrado expuestas | Viven en Key Vault, nunca en el repositorio |

## 7. Plan de pruebas
| Tipo | ¿Aplica? | Motivo |
|---|---|---|
| Unitarias | Sí | Derivación del `sub`, validadores del cuerpo, estados de la cuenta, emisión y huella de tokens |
| Integración | Sí | MongoDB y Redis reales en contenedor, con un doble del verificador de Firebase |
| Seguridad negativa | Sí | Token inválido, cuenta suspendida, conflicto de cuenta, límite de peticiones y registros sin datos personales |
| Contrato | Sí | Respuestas y errores en el OpenAPI |
| Arquitectura | Sí | El controller no toca MongoDB (spec 002) |

## 8. Decisiones
- **Se hereda lo ya aprobado en HU-001 y TT-API-12:** `sub` derivado del `uid`, celular cifrado más hash, `aceptaAviso` y `deviceId` obligatorios, 409 por conflicto y respuesta de cuatro campos. Motivo: es lo que el líder ya decidió y lo que el código del repositorio histórico implementa; esta spec nace del Excel de endpoints, que se ajustó a ello.
- **Registro y login en un solo endpoint:** el número ya viene verificado por Firebase, así que no hay contraseña ni paso aparte de registro; 201 distingue la cuenta nueva.
- **El nombre se pide después:** la cuenta se crea con `perfilCompleto = false` y la persona completa su perfil con `PUT /me` (spec 017).
- **Token de renovación opaco y con huella:** permite revocarlo y detectar su reuso (spec 016).
- **Sin SMS propio:** lo envía Firebase; el backend nunca ve el código.

## 9. Decisiones de la revisión, riesgos y dudas
- **Nota (2026-11-12, spec 037 R-13):** la expulsión de la sesión más antigua al abrir la 11.ª (R-10) también debe emitir `sesion_revocada { sid }`, para que la 037 borre los dispositivos de avisos ligados a ese `sid`. Esta spec no cambia su contrato HTTP; el evento es un requisito nuevo que se concreta al implementar la 037.
Decisiones tomadas en la revisión del 2026-11-04. Quien aprueba la spec las acepta; si alguna no convence, se cambia aquí antes de aprobar.

- **`sesiones` y no `refresh_tokens` (decidido).** Es una sola colección: un documento por dispositivo con la huella vigente del token de renovación, `huellasUsadas`, `deviceId` y `venceEn`. La «familia de rotación» de HU-001 equivale a la sesión: `familiaId` = `sid`. Mantiene una sola fuente para renovar (016) y listar o cerrar sesiones (018).
- **SMS (decidido).** Para la evaluación se usa el emulador de Firebase y números de prueba; los SMS reales esperan al plan de pago, que no se activa por el costo cero.
- **Versiones de `aviso_privacidad` y `terminos` (decidido).** Se guardan como la constante `1.0` en configuración hasta que el texto legal esté vigente; cambiarla exige una spec.
- **Librería de verificación de Firebase (decidido).** Se reutiliza `FirebaseAdmin` (ya usada en el repositorio del equipo), previa evaluación de la dependencia en `Memoria.md`.
- **Límite por IP en autenticación (decidido).** 10 peticiones por minuto por IP en `/auth/*`, como fija la matriz de límites; con dos réplicas el efectivo es 20.

## Nota de enmienda (2026-11-29, nota informal del 2026-11-12)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-29» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan. Origen: auditoría de specs del 2026-11-29 (KNOCK-266). Solo documentación: no cambia código, contratos ni valores.
- **Motivo:** la nota del 2026-11-12 pide emitir `sesion_revocada { sid }` al expulsar la sesión más antigua (R-10). No tiene línea de firma.
- **Texto vigente:** el requisito de emitir `sesion_revocada` en todas las vías en que una sesión termina lo fija la spec 037 (R-13 y CA-18, nota firmada el 2026-11-24). Esta spec no agrega ni cambia nada: la nota del 2026-11-12 es informativa y su alcance lo cubre esa firma.

## Nota de enmienda (2026-11-29, versión 1.1 del aviso)
- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-11-29 (versión 1.1 del aviso)» de la sección Aprobación. Mientras esté sin marcar no se fusiona el cambio de configuración. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** §9 fija las versiones como la constante `1.0` hasta que el texto legal esté vigente y pide una spec para cambiarla. El aviso de privacidad publicado pasa a la versión 1.1 (frontend, landing): suma CURP, mensajes del chat, asistente de IA, sugerencia de oficio con foto y la comprobación de integridad (inactiva).
- **E-01:** `Consentimientos:AvisoPrivacidad`, `Consentimientos:Opcionales` (spec 039, R-23) y `Verificacion:AvisoVersion` (spec 025, R-09) valen `1.1`. `Consentimientos:Terminos` sigue en `1.0`: los términos no cambian.
- **E-02:** Los registros ya guardados no se reescriben: conservan la versión que la persona aceptó. No se vuelve a pedir la aceptación a las cuentas existentes; esta spec no lo define. Las cuentas nuevas registran `1.1` y un cambio posterior de un consentimiento opcional guarda `1.1`.
- **E-03:** Desde el despliegue, `POST /api/v1/me/verificacion` con `versionAviso` `1.0` responde 422 `consent_required` (spec 025). La app que envía `1.1` se publica después del backend.
- **CA-E01:** Dada la configuración de Identidad, cuando se leen las versiones, entonces el aviso, los opcionales y la verificación valen `1.1` y los términos `1.0`. Prueba: `tests/UnitTest/Identity/Spec015VersionDelAvisoTests.cs` → `Version_Configurada_CA_015_E01`.

## Nota de enmienda (2026-12-01, versión 1.2 del aviso)

- **Estado de esta enmienda:** PROPUESTA SIN FIRMA; vale desde que se firma la línea «Enmienda 2026-12-01 (versión 1.2 del aviso)» de la sección Aprobación. La aprobación original y las enmiendas ya firmadas se conservan.
- **Motivo:** el aviso de privacidad de la app pasa a la versión 1.2 junto con la publicación de los términos (`Documentacion/05_Evaluacion_y_Estado/borradores_legales/AVISO_APP_v1.2_cambios.md`, texto que aprueba José). Agrega lo que hoy no dice: los datos de reportes, apelaciones y bloqueos, el texto de una respuesta del asistente cuando la persona la reporta (spec 043, enmienda del 2026-12-01) y el aviso de seguridad de una recuperación de acceso (spec 039, enmienda del 2026-12-01).
- **E-01:** `Consentimientos:AvisoPrivacidad`, `Consentimientos:Opcionales` y `Verificacion:AvisoVersion` valen `1.2`. `Consentimientos:Terminos` sigue en `1.0`: la página `/terminos/` publica por primera vez esa versión.
- **E-02:** igual que en la enmienda de la versión 1.1: los registros guardados no se reescriben, no se vuelve a pedir la aceptación a cuentas existentes y las cuentas nuevas registran `1.2`.
- **E-03:** desde el despliegue, `POST /api/v1/me/verificacion` con `versionAviso` `1.1` responde 422 `consent_required`. Orden: se publica el aviso 1.2 en la landing, se despliega el backend y se publica la app que envía `1.2`.
- **CA-E01:** Dada la configuración de Identidad, cuando se leen las versiones, entonces el aviso, los opcionales y la verificación valen `1.2` y los términos `1.0`.
- **No cambia:** el flujo de registro ni los consentimientos guardados.

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-04
- [x] Sin conflicto con la constitución
- [x] Enmienda 2026-11-29 — nombre: José Julián Hernández Hernández fecha: 2026-11-29
- [x] Enmienda 2026-11-29 (versión 1.1 del aviso) — nombre: José Julián Hernández Hernández fecha: 2026-11-29
- [x] Enmienda 2026-12-01 (versión 1.2 del aviso) — nombre: José Julián Hernández Hernández fecha: 2026-12-01
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
