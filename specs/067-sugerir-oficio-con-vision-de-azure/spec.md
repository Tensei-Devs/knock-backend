# Spec 067 — Sugerir el oficio a partir de la foto de la solicitud, con el análisis de imágenes de Azure

> **Estado:** Aprobada · **Repositorio:** knock-backend · **Rector:** `constitution.md`
> **Jira:** KNOCK-266 (relacionada con KNOCK-77 y KNOCK-108, que **no** quedan cumplidas con esta spec) · **Sprint:** 5 · **Responsable:** por asignar
> **Otra parte en:** knock-frontend, spec 051 «Sugerencia de oficio». Los nombres que comparten están en §5.1.
> **Fuentes:** requisitos del profesor (citados en §1) · `docs/DECISION_TECNICA.md` (IA en el producto) · ADR-006 (regiones y costos) · ADR-008 (la IA es solo de Azure) · specs 020 (R-04, fotos de solicitud), 024 (topes y filtro), 027 (búsqueda por sinónimos), 031 (moderación y topes), 045 y 046 (catálogo de oficios), 052 (asistente), 058 (`IMediaApi`) y 062 (fotos privadas) · `docs/descripcion-del-proyecto.md` §11.2 · TT-ML-01 y HU-057
> **Skills:** `ai-features`, `vertical-slice-api`, `security-core`, `testing-strategy-backend`

## 1. Objetivo
Cumplir con la parte de aprendizaje automático de lo que pide el profesor con **un servicio administrado de Azure**, sin entrenar un modelo propio ni crear un proyecto aparte, y sin presentar reglas como si fueran un modelo.

**Texto escrito del profesor** (documento de requisitos, punto 16, citado tal cual):
> «-Al menos deberá de tener una función de ML y  IA generativa dentro del proyecto Móvil»

**Texto escrito del profesor** (punto 19, citado tal cual):
> «19.- Proyectos ML (Machine Learning  e IA Generativa) Para los proyectos ML e IA Generativa que se requieran en su proyecto 3 Se podrán usar las funciones que ofrecen la nube que seleccionaron. Sí no se tiene esos servicios deberán de crearlos. La creación de los proyectos ML e IA Generativa deberán desarrollarse usando las mismas prácticas que backend y móvil»

El punto 19 permite usar las funciones que ofrece la nube elegida (Azure) y solo pide crearlas si la nube no las tiene. Por eso esta spec usa una función de Azure y descarta el modelo propio.

**Qué se propone:** que la persona que no sabe qué oficio necesita (HU-057, «No sé cuál») reciba hasta tres oficios sugeridos a partir de la **foto de su solicitud**, que ya es obligatoria (spec 020, R-04). Las etiquetas visuales las calcula el análisis de imágenes de Azure AI Vision; Knock las traduce a oficios con una tabla escrita a mano. La persona decide.

**Qué es aprendizaje automático y qué no (se dice igual en toda pantalla, documento y demostración):**

| Pieza | Qué es |
|---|---|
| Etiquetar lo que hay en la foto (`tags` de Azure AI Vision) | **Aprendizaje automático**: modelo preentrenado por Microsoft. Knock no lo entrena ni lo ajusta. |
| Tabla «etiqueta → oficio», umbral y orden de las sugerencias | **Reglas** escritas por el equipo. |
| Respaldo por palabras y sinónimos (spec 027) | **Reglas**. No es aprendizaje automático. |
| Orden «Recomendadas» (spec 021, R-05) | **Reglas**. No es aprendizaje automático. |

## 2. Historia y alcance
**2.1 Historia.** Como persona que no sabe qué oficio necesita, quiero que Knock mire la foto de mi problema y me sugiera el oficio, para elegir más rápido.

**2.2 Dentro**
- `POST /api/v1/asistente/sugerencia-oficio` en el módulo `Assistant` de Mercado, detrás de un interruptor apagado por omisión.
- Un cliente de Azure AI Vision (solo la función de etiquetas) con identidad administrada.
- La tabla etiqueta → oficio versionada, y el respaldo con la detección por sinónimos de la spec 027.
- El recurso de Azure en Terraform detrás de `enable_azure_vision`, en el nivel gratuito.
- Un conjunto de fotos de evaluación hecho por el equipo y un reporte que compara contra líneas base.

**2.3 Fuera**
- Entrenar o publicar un modelo propio (ML.NET, Custom Vision, clasificación personalizada de Language). Ver §13, D-01.
- Cambiar «Recomendadas», las oleadas, el rango de precio o la búsqueda de la spec 027.
- IA generativa (spec 052) y moderación (spec 031): esta función no modera nada.
- Guardar fotos, etiquetas o resultados; reentrenar o aprender de lo que hacen las personas.
- Crear el recurso de Azure: lo autoriza de forma expresa la persona dueña de la suscripción (R-10).
- Decidir algo sin la persona: no crea solicitudes ni filtra técnicos por sí sola.

## 3. Requisitos
- **R-01:** **Ruta.** `POST /api/v1/asistente/sugerencia-oficio` exige JWT y cuerpo `{ archivoId?, texto?, consentimientoAnalisisFoto? }`, de 4 KB como máximo (413 si lo excede). Debe venir al menos `archivoId` o `texto`; con ninguno, 422. `archivoId` son 32 hexadecimales; `texto` mide de 8 a 500 caracteres después de recortar. Errores de campo: 422 con `errors.<campo>` sin repetir el valor; cuerpo ilegible, 400.
- **R-02:** **Foto propia y lista.** `archivoId` debe ser un archivo del `sub` del token, con `uso = solicitud` y estado `listo` (la foto ya pasó el procesamiento y la moderación con falla cerrada de la spec 062, R-04). Se comprueba con `IMediaApi.IsReadyAndOwnedByAsync` (spec 020). Ajeno, inexistente, de otro uso o no listo: `404 photo_not_found`, igual en todos los casos.
- **R-03:** **Consentimiento por llamada.** Si viene `archivoId`, `consentimientoAnalisisFoto` debe ser `true`; si falta o es `false`, 422 con `errors.consentimientoAnalisisFoto` y no se toca la foto. El servidor no guarda el consentimiento: cada llamada lo trae. El aviso de privacidad que lo acompaña lo define la app (051) y la página de privacidad; R-12 fija lo que debe decir.
- **R-04:** **Qué sale de Knock.** Solo los bytes de la versión reducida y sin metadatos de la foto (`reducida.jpg`, spec 062, R-04), enviados en el cuerpo de la petición. No sale un enlace firmado, ni el `sub`, ni el `archivoId`, ni el `texto`, ni el nombre del blob. Mercado la lee con un método nuevo de `IMediaApi` que solo entrega los bytes de una foto propia y lista; ningún otro módulo lee `archivos` (spec 058, §7).
- **R-05:** **Llamada a Azure.** Un puerto `IClasificadorDeFoto` con una implementación para Azure AI Vision, función de etiquetas únicamente (`features=tags`, `language=en`, versión de API fija por configuración), con tiempo límite total de 5 segundos y a lo más un reintento si el tiempo alcanza. La credencial es la identidad administrada de Mercado (rol `Cognitive Services User` solo sobre ese recurso); no hay llaves ni `local_auth`. Sin dependencia nueva de paquetes: se usa `HttpClient` y `Azure.Identity`, que Mercado ya tiene. Tras 5 fallos seguidos, un cortacircuito se abre 60 segundos y las llamadas van directo al respaldo.
- **R-06:** **De etiquetas a oficios (reglas).** Un archivo versionado y escrito a mano (`etiqueta`, `oficioClave`, `peso` de 0 a 1) traduce las etiquetas de Azure a oficios activos del catálogo (spec 045). El `puntaje` de un oficio es el máximo de `confianza × peso` entre sus etiquetas; no es una probabilidad de acierto. Se devuelven como máximo 3 oficios, de mayor a menor, solo los que llegan a `SugerenciaOficio:Umbral`. El umbral y la tabla se fijan con las fotos de ajuste de R-13, nunca con las de evaluación. Un oficio desactivado en el catálogo no aparece aunque la tabla lo mencione.
- **R-07:** **Respaldo a prueba de fallos.** Si el interruptor está apagado, Azure no responde (tiempo, 401, 403, 429, 5xx, cortacircuito), se agotó un tope (R-09), Redis no responde, o ninguna etiqueta llega al umbral, la ruta **no falla**: si vino `texto`, responde con la detección de oficio por palabras y sinónimos de la spec 027 (`fuente = sinonimos`); si no, responde `sin_sugerencia`. Una caída de Azure nunca produce un 5xx en esta ruta.
- **R-08:** **Respuesta.** `200 { estado, fuente, motivoRespaldo?, sugerencias: [{ oficioClave, nombre, puntaje? }] }`. `estado` es `sugerido` o `sin_sugerencia` (lista vacía). `fuente` es `azure_vision`, `sinonimos` o `ninguna`. `motivoRespaldo` (solo si `fuente` no es `azure_vision`) es `disabled`, `unavailable`, `limit` o `no_match`. `puntaje` solo viene con `azure_vision`; con `sinonimos` no existe. Con `texto` y foto a la vez y Azure con resultado, manda el resultado de Azure.
- **R-09:** **Topes de costo.** Antes de llamar a Azure se reserva la llamada en Redis con una operación atómica, como en la spec 031 (R-11): tope mensual global `SugerenciaOficio:Limites:LlamadasPorMes` (4 000 por omisión), tope global por minuto `LlamadasPorMinuto` (15) y tope por persona y día `LlamadasPorPersonaPorDia` (5). Son menores que el nivel gratuito de Azure (5 000 al mes y 20 por minuto, consulta del 2026-11-28; se confirma otra vez antes de encender). Si un tope se agota o Redis no responde, no se llama a Azure y rige R-07 con `motivoRespaldo = limit` o `unavailable`.
- **R-10:** **Interruptor, Terraform y autorización.** `SugerenciaOficio:Habilitado` es `false` por omisión: apagado, no se lee la foto ni se llama a Azure. En Terraform, la variable `enable_azure_vision` (`false` por omisión, la misma en `deploy/infra` y `deploy/apps`, como `enable_content_safety`) crea el recurso `ComputerVision` con `sku_name = "F0"` escrito en el código y no como variable, `custom_subdomain_name`, `local_auth_enabled = false`, ubicación `azure_vision_location` (`westus` por omisión) y la identidad administrada de Mercado con `Cognitive Services User` solo sobre él. Cambiar a un nivel de pago exige una enmienda de esta spec. **Crear el recurso o encender el interruptor en un entorno requiere la autorización expresa de la persona dueña de la suscripción; esta spec no la da.** Los cambios en `deploy/**` y la excepción de seguridad del recurso (como EXC-034 para Content Safety) van en un cambio aparte.
- **R-11:** **Límites de la ruta.** Política `asistente-ia` (10 por minuto por `sub`, spec 052) con 429 y `Retry-After`; `Cache-Control: private, no-store`. No hay caché del resultado ni en Redis (la foto es privada).
- **R-12:** **Privacidad.** Knock no guarda ni registra la foto, sus etiquetas, el texto ni el resultado; los registros llevan solo `estado`, `fuente`, `motivoRespaldo`, cantidad de sugerencias y latencia, sin `sub`, `archivoId` ni etiquetas. Antes de encender se confirma, con la documentación vigente de Microsoft, qué conserva Azure de las imágenes enviadas y se escribe en el aviso de privacidad (lo que se confirme, no lo que se suponga). El aviso debe decir también que la foto se procesa en un servicio de Azure fuera de México (región `westus`), que solo se envía si la persona lo acepta en esa solicitud y que Knock no la guarda para esto. La foto de una solicitud sigue siendo privada (spec 062, R-05): esta ruta no genera ninguna dirección pública.
- **R-13:** **Evaluación medida y honesta.** Con un conjunto de fotos hecho por el equipo (§10) se mide, para cada oficio incluido: exactitud al primer lugar y entre los tres, F1 macro, matriz de confusión, proporción sin sugerencia, latencia (p95) y proporción de fallos de Azure. Se calculan con las mismas fotos las líneas base: (1) elegir siempre el oficio más frecuente y (2) la detección por sinónimos de la spec 027 sobre un texto corto que alguien del equipo escribe para cada foto sin ver el resultado de Azure. Se reporta también la combinación de R-07. Si Azure no supera a las líneas base, el reporte lo dice con esas palabras y se revisa si se muestra la función. Las cifras solo valen para ese conjunto pequeño y no describen cómo funciona con personas reales.
- **R-14:** **Cómo se nombra.** Toda documentación y respuesta distingue `azure_vision` (aprendizaje automático preentrenado de Azure más una tabla de reglas) de `sinonimos` (reglas). Nunca se llama aprendizaje automático al respaldo ni a «Recomendadas». No se dice que Knock entrenó un modelo.
- **R-15:** **Aislamiento del proveedor.** Como el análisis de imágenes 4.0 de Azure está anunciado para retirarse el 2028-09-25 (documentación consultada el 2026-11-28), el proveedor queda detrás de `IClasificadorDeFoto` y cambiarlo no toca la ruta, la tabla ni el contrato.

## 4. Criterios de aceptación
- **CA-01:** Dada la función encendida, una foto propia lista, `consentimientoAnalisisFoto = true` y un servidor de prueba de Azure que devuelve etiquetas de tuberías y llaves de agua, cuando se llama, entonces responde 200 con `fuente = azure_vision`, `estado = sugerido`, como máximo 3 oficios activos ordenados por `puntaje`.
- **CA-02:** Dado el servidor de prueba, cuando se inspecciona lo que recibe, entonces es un cuerpo binario JPEG sin metadatos, con la identidad administrada como credencial, sin `sub`, `archivoId`, texto ni enlace firmado.
- **CA-03:** Dado `archivoId` sin `consentimientoAnalisisFoto` o con `false`, entonces 422 con `errors.consentimientoAnalisisFoto` y el servidor de prueba no recibe nada.
- **CA-04:** Dado un `archivoId` ajeno, inexistente, de otro uso o no listo, entonces 404 `photo_not_found` con el mismo cuerpo en los cuatro casos y sin llamada a Azure.
- **CA-05:** Dado el interruptor apagado, Azure con tiempo agotado, 401, 403, 429 o 5xx, el cortacircuito abierto, un tope agotado o Redis caído, cuando llega `texto`, entonces 200 con `fuente = sinonimos` y el `motivoRespaldo` que corresponde; y sin `texto`, 200 con `sin_sugerencia` y `fuente = ninguna`. Nunca un 5xx.
- **CA-06:** Dadas etiquetas que no llegan al umbral, entonces `motivoRespaldo = no_match` y rige CA-05.
- **CA-07:** Dado un oficio desactivado en el catálogo y una etiqueta que la tabla le asigna, entonces no aparece.
- **CA-08:** Dados los topes de R-09, cuando se hacen llamadas simultáneas que juntas los superan, entonces solo pasan las que caben, el resto va al respaldo y ninguna llama a Azure por encima del tope.
- **CA-09:** Dada una petición sin token, con texto fuera de rango, sin `archivoId` ni `texto`, con cuerpo ilegible, de más de 4 KB o por encima del límite, entonces responde 401, 422, 422, 400, 413 o 429 sin repetir el contenido.
- **CA-10:** Dadas las respuestas de error, registros, trazas, caché y base de datos, cuando se inspeccionan tras llamadas con foto y con texto, entonces no contienen la foto, las etiquetas, el texto, el `archivoId` ni el `sub`, y no existe ninguna copia de la foto fuera de su blob privado.
- **CA-11:** Dado el contrato publicado, entonces la ruta declara sus respuestas (incluidos 404, 413, 422 y 429), el cambio es solo aditivo para `oasdiff` y la puerta de entrada la enruta con sesión.
- **CA-12:** Dado el plan de Terraform con `enable_azure_vision = false`, entonces no define ningún recurso de Vision ni rol; con `true`, define uno solo de tipo `ComputerVision`, nivel `F0`, sin llaves locales, y el rol sobre ese recurso; y la variable de nivel no existe.
- **CA-13:** Dada la tabla etiqueta → oficio, cuando se valida, entonces todos los oficios existen en el catálogo, los pesos están entre 0 y 1 y no hay filas duplicadas.
- **CA-14:** Dado el conjunto de evaluación, cuando se valida, entonces cada oficio incluido tiene al menos 12 fotos (4 de ajuste y 8 de evaluación) sin ninguna repetida entre los dos grupos, con su autoría, su fuente o licencia y sin metadatos, rostros, direcciones ni placas.
- **CA-15:** Dadas las etiquetas guardadas de una corrida real, cuando se genera el reporte, entonces trae los indicadores de R-13 para Azure, las dos líneas base y la combinación, sobre las mismas fotos, y es reproducible sin llamar a Azure.

**4.1 Criterio → prueba prevista**

| Criterio | Prueba prevista |
|---|---|
| CA-01 a CA-08 | `IntegrationTest/Assistant/Spec067SugerenciaTests` (con un servidor de Azure simulado) |
| CA-09, CA-10 | `SecurityTest/Assistant/Spec067SeguridadTests` |
| CA-11 | `ContractTest/Spec067ContractTests` |
| CA-12 | prueba de la configuración de Terraform (`terraform validate` y plan en el CI de infraestructura) |
| CA-13 a CA-15 | `UnitTest/Assistant/Spec067EvaluacionTests` (datos y reporte; ninguna prueba del CI llama a Azure) |

## 5. Contrato
| Ruta | Quién | Entrada | Éxito | Errores |
|---|---|---|---|---|
| `POST /api/v1/asistente/sugerencia-oficio` | persona con sesión | `{ archivoId?, texto?, consentimientoAnalisisFoto? }` | `200` (R-08) | `400`, `401`, `404 photo_not_found`, `413`, `422`, `429` |

La puerta de entrada declara las rutas del asistente una por una: se agrega la entrada de esta. El cambio de contrato es solo aditivo.

### 5.1 Nombres compartidos con la app (frontend 051)
| Qué | Valor |
|---|---|
| Ruta | `POST /api/v1/asistente/sugerencia-oficio` |
| Cuerpo | `{ archivoId?, texto?, consentimientoAnalisisFoto? }` (la foto es el `archivoId` de la subida privada de la spec 062) |
| Respuesta | `{ estado: sugerido \| sin_sugerencia, fuente: azure_vision \| sinonimos \| ninguna, motivoRespaldo?: disabled \| unavailable \| limit \| no_match, sugerencias: [{ oficioClave, nombre, puntaje? }] }` |
| Errores | `photo_not_found` (404); 422 con `errors.consentimientoAnalisisFoto`, `errors.texto`, `errors.archivoId`; 413; 429 con `Retry-After` |
| Lo que la app debe mostrar | «sugerencia automática, tú decides»; con `fuente = sinonimos`, nunca «análisis de tu foto»; la aceptación de enviar la foto a un servicio de Azure fuera de México, por solicitud |
| Si la ruta no responde o falla | la app sigue con la elección manual del oficio |
| Interruptores | servidor: `SugerenciaOficio:Habilitado` (`false`); Terraform: `enable_azure_vision` (`false`) |

## 6. Modelo de datos
Sin colecciones nuevas ni campos nuevos. Archivos versionados: la tabla etiqueta → oficio, el conjunto de evaluación con su ficha (autoría, fuente, licencia), las etiquetas guardadas de la corrida real y el reporte.

## 7. Arquitectura y componentes
En Mercado, módulo `Assistant`: el puerto `IClasificadorDeFoto`, la implementación para Azure AI Vision (`HttpClient` y `Azure.Identity`), el traductor etiqueta → oficio, la reserva de topes en Redis y la ruta. Reutiliza la detección de la spec 027 para el respaldo y `IMediaApi` para leer la foto (un método nuevo de solo lectura). Sin servicio nuevo, sin proyecto de entrenamiento y sin modelo en la imagen. Terraform: el recurso en `deploy/infra`, el rol y las variables de entorno en `deploy/apps`.

## 8. Dependencias
- Specs 002, 009, 011, 020 (fotos obligatorias), 024 y 031 (patrón de topes y falla segura), 027 (respaldo), 045 (catálogo), 052 (módulo y límites), 058 y 062 (`IMediaApi` y fotos privadas). Para la demostración en el teléfono: frontend 051 y un despliegue autorizado de Mercado.
- **Requisito previo, no cumplido hoy:** el recurso de Azure no existe; crearlo es un cambio de infraestructura con autorización expresa (R-10). El 2026-11-28 la suscripción no tiene ninguna cuenta de servicios cognitivos creada.
- **Documentos a actualizar si se aprueba:** `docs/DECISION_TECNICA.md` (la fila «IA en el producto» menciona ML.NET, que esta spec no usa), `docs/descripcion-del-proyecto.md` §11.2 (qué está construido; HU-060 y TT-ML-01 siguen pendientes) y el aviso de privacidad de la landing.
- Ninguna spec aprobada necesita enmienda: esta ruta es nueva y no cambia la 020, la 027, la 052 ni la 062.

## 9. Amenazas y controles
| Amenaza | Control | Caso |
|---|---|---|
| Presentar reglas como aprendizaje automático | `fuente` explícita, tabla de qué es qué y nombres fijos | CA-01, CA-05 |
| Métrica inflada por ajustar con las fotos de evaluación | Fotos de ajuste y de evaluación separadas y sin repetición | CA-14 |
| Foto de otra persona enviada a Azure (IDOR) | Dueño comprobado con `IMediaApi`; 404 uniforme | CA-04 |
| Foto privada sin permiso de la persona | Consentimiento por llamada y solo bytes sin metadatos | CA-02, CA-03 |
| Foto, etiquetas o texto en registros, caché o base | Nada se guarda ni se registra | CA-10 |
| Costo fuera de control | Nivel F0 fijo, topes menores al gratuito, interruptor apagado | CA-08, CA-12 |
| Caída o límite de Azure rompe la pantalla | Respaldo y nunca 5xx | CA-05 |
| Fuga de credenciales | Identidad administrada, sin llaves, rol solo sobre ese recurso | CA-12 |
| Abuso que consume cuota gratuita | Sesión, límite por minuto y topes por persona | CA-08, CA-09 |
| La sugerencia se toma como decisión | Solo sugiere; la persona elige | CA-01 |

## 10. Plan de pruebas
Integración de la ruta con un servidor de Azure simulado (respuestas, tiempos agotados y errores), seguridad negativa, contrato y Terraform. **Evaluación (R-13):** el equipo reúne fotos propias (sin personas, rostros, direcciones, placas ni documentos; metadatos quitados) o de licencia libre registrada; mínimo 12 por oficio incluido, etiquetadas por dos personas por separado (las que no coinciden se descartan y se cuentan); 4 por oficio van a «ajuste» (umbral y tabla) y 8 a «evaluación», que no se mira antes de congelar la tabla. Una corrida real y manual contra Azure, con autorización, guarda las etiquetas devueltas; el reporte se calcula después de esos archivos sin llamar a Azure y se publica con sus límites. El CI valida los datos y recalcula el reporte, no llama a Azure.

## 11. Escenarios
**Positivo:** la foto de una llave que gotea sugiere plomería y la persona la elige. **Negativo:** la foto de un pastel queda `sin_sugerencia` o recibe una sugerencia equivocada: ambos resultados se anotan como se vean. **Error esperado:** Azure agotó el tiempo y la persona recibe la detección por palabras si escribió texto. **Límite:** la función apagada (respuesta con `motivoRespaldo = disabled`) y el tope mensual agotado. Los ejemplos ilustran el uso; no son resultados medidos.

## 12. Definición de terminado
CA-01 a CA-15 con prueba, `python scripts/sdd_lint.py --trace 067` en OK, tabla, conjunto de evaluación, ficha y reporte publicados con sus límites, OpenAPI, `docs/endpoints.md` y `docs/rate-limit-matrix.md` al día, gates de `AGENTS.md §5` y memoria. Para decir que el requisito del profesor está demostrado hace falta además que el recurso exista con autorización, que la función esté encendida en el entorno desplegado y verla funcionar en el teléfono con una foto real.

## 13. Decisiones pendientes de quien aprueba
- **D-01 (la principal): qué servicio de Azure.** Comparación hecha el 2026-11-28 con `az` en solo lectura (`az cognitiveservices account list-kinds` y `list-skus` por región) y con la documentación de Microsoft:

| Opción | Disponible y gratis en las regiones permitidas | Encaje con Knock | Veredicto |
|---|---|---|---|
| **A. Azure AI Vision, análisis de imágenes (etiquetas) sobre la foto de la solicitud** | `ComputerVision` F0 y S1, sin restricciones, en `westus`, `norwayeast`, `francecentral` y `northcentralus`; ninguno en `chilecentral`. La documentación del servicio lista como regiones del análisis de imágenes a `westus` y `francecentral` entre las permitidas. F0: 5 000 transacciones al mes y 20 por minuto | Las fotos ya son obligatorias y privadas (spec 020 y 062); sin entrenamiento, sin almacenamiento nuevo, identidad administrada y el patrón de interruptor y Terraform de Content Safety | **Elegida** |
| B. Azure AI Language, funciones preentrenadas (sentimiento, frases clave) | `TextAnalytics` F0 y S en las mismas cuatro regiones | No hay en los requisitos de Knock una función que las necesite: las opiniones ya tienen reglas y moderación, y las frases clave no dan un oficio | Descartada por encaje |
| C. Azure AI Language, clasificación personalizada | `LanguageAuthoring` aparece como tipo, pero `list-skus` no devolvió ningún nivel en ninguna de las cinco regiones | Exige datos rotulados, entrenamiento, publicación del modelo y una cuenta de almacenamiento; es justo el «modelo propio» que se descarta | Descartada |
| D. Modelo propio (ML.NET o Custom Vision) | `CustomVision.Training` solo en `northcentralus` | Datos sintéticos y entrenamiento propio; no es una función que ofrece la nube | Descartada por el requisito del dueño |

  *Por qué A:* es la única que cumple a la vez gratis (F0), sin entrenamiento, en `westus` y con un caso de uso que ya existe en el producto. **No verificado:** que la suscripción permita crear la cuenta F0 (el límite de cuentas gratuitas por región no aparece en `az cognitiveservices usage list`), qué conserva Azure de las imágenes enviadas, si aparece algún aviso de uso responsable al crear el recurso y cuánto acierta con fotos de oficios (para eso es la evaluación de R-13). La documentación de `northcentralus` y `norwayeast` no las lista para el análisis de imágenes aunque `az` ofrece F0 allí; se usa `westus`.
- **D-02:** ¿Se acepta que la foto se procese en `westus` (fuera de México) con aviso y consentimiento por solicitud? *Propuesta: sí, como R-03 y R-12.*
- **D-03:** ¿Quién autoriza y cuándo se crea el recurso y se enciende `enable_azure_vision`? Lo decide la persona dueña de la suscripción; esta spec no lo hace. *Propuesta: crearlo solo cuando la spec y el aviso estén aprobados, y apagarlo después de la evaluación (ADR-006).*
- **D-04:** ¿Qué oficios entran en la tabla y en la evaluación? *Propuesta: los activos del catálogo que se puedan fotografiar con claridad; la lista final se escribe en la ficha.*
- **D-05:** Si se aprueba, la descripción del proyecto debe decir qué está construido y que HU-060 y TT-ML-01 siguen pendientes.

## 14. Decisiones tomadas sin consulta
1. **En Mercado, módulo `Assistant`**, sin servicio nuevo ni proyecto de entrenamiento.
2. **Solo la función de etiquetas**, en inglés, sin descripciones de la imagen: menos regiones restringidas y menos datos de vuelta.
3. **Una sola foto por llamada** (la principal): cuida la cuota gratuita. Varias fotos serían otra enmienda.
4. **Respaldo por sinónimos en vez de error**, a diferencia del borrador anterior: la persona nunca se queda sin camino y la respuesta dice de dónde vino.
5. **Sin caché**: la foto es privada y el resultado depende de ella.

## 15. Riesgos y limitaciones
- Un modelo general de etiquetas no está entrenado para oficios: fotos de cerca de una pieza pueden dar etiquetas que la tabla no asocia con nada o que apuntan a otro oficio. Es la razón de la evaluación y del respaldo.
- La tabla y el conjunto de evaluación los escribe el mismo equipo y el conjunto es pequeño: las cifras son orientativas.
- Las etiquetas salen en inglés y la tabla depende de sus nombres; un cambio del modelo de Microsoft puede alterarlas.
- El análisis de imágenes 4.0 se retirará el 2028-09-25; el puerto de R-15 limita el costo de cambiarlo.
- El nivel gratuito tiene cuota mensual: con el tope de R-09 la función cae al respaldo antes de agotarla.
- **Estimación sin medir** del backend: 7 a 11 horas (cliente, tabla y ruta con pruebas, 4 a 6; topes y respaldo, 1 a 2; Terraform, 1 a 2; fotos de evaluación y reporte, 2 a 4 aparte). La app suma 3 a 5. No incluye CI, revisión ni despliegue.

## Aprobación
- [x] Revisor 1 — nombre: José Julián Hernández Hernández fecha: 2026-11-28
- [x] Sin conflicto con la constitución
- **Estados:** Borrador → Aprobada (una persona; habilita el código) → Implementada (tras el merge)
