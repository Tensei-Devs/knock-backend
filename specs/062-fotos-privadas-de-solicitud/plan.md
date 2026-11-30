# Plan 062 — Flujo privado de fotos de solicitud (KNOCK-271)

> Parte de `spec.md` (estado Aprobada, con sus enmiendas del 2026-11-23 y 2026-11-29). Redactado el 2026-11-29 a partir de la spec y de lo que ya hace el código de `sprint-05`; no agrega requisitos.

## Enfoque
No hay endpoints ni colecciones nuevos: se expone por la misma ruta `POST /api/v1/imagenes/subidas` el flujo privado que ya existe en el módulo `Media` (`MediaService`, colección `archivos` de la spec 058, `AlmacenBlob`, `IMediaApi`).
1. **Propósito nuevo.** `PropositoImagenExtensions.Solicitud` (constante junto al enum `PropositoImagen`, que solo tiene `Perfil` y `Trabajo` porque `solicitud` no pasa por el flujo público) y el validador del cuerpo aceptan `perfil`, `trabajo` y `solicitud`; un valor desconocido, un tipo fuera de JPEG/PNG/WebP o un tamaño fuera de 1 a 5 242 880 responden 422 sin repetir el valor.
2. **Despacho por propósito.** `ImagenesController` deja `perfil` y `trabajo` en `SubidaImagenService` (flujo público de la spec 032, sin cambio) y manda `solicitud` a `MediaService.CreateUploadAsync` con `uso = solicitud`, con la misma forma de respuesta (`id` de 32 hexadecimales, enlace de subida a `cuarentena/{blobKey}`, plazos).
3. **Traductor de resultados.** Un solo traductor de `MediaOutcome` a los códigos de la spec 032 (`upload_not_found`, `upload_expired`, `file_not_uploaded`, `image_rejected`, `moderation_unavailable`, `storage_unavailable`…) más `limit_exceeded`: 429 con `Retry-After` cuando hay 10 subidas pendientes vigentes (spec 058 R-09 y R-11).
4. **Confirmación privada.** Comprueba dueño (404 uniforme), vigencia y propiedades del blob, descarga, limpia metadatos y reduce, modera con falla cerrada (spec 031) y mueve el blob a `archivos/{blobKey}/original.jpg` y `reducida.jpg` de la cuenta privada. Responde `{ id, ancho, alto, bytes }` sin `url`: el contrato publicado deja `url` requerida y la propiedad se omite del JSON para `solicitud` (enmienda 2026-11-23, para no romper a `oasdiff`). Nunca se publica en `imagenes-publicas`.
5. **Sin cambios en solicitudes.** `POST /api/v1/solicitudes` y sus adaptadores `MediaRequestPhotos` y `MediaVisitPhotos` no cambian (spec 020 R-04); el gateway ya enruta `/api/v1/imagenes/{**resto}`.
6. **Contrato y specs hermanas.** OpenAPI de Mercado regenerado y prueba de contrato; las specs 032 (R-04, CA-02) y 058 (§7) quedan alineadas por sus propias enmiendas.

## Archivos que se crean o cambian
- Mercado, módulo `Media`: `Controllers/V1/ImagenesController.cs`, `Validators/PedirSubidaImagenRequestValidator.cs`, `Domain/ImagenPublica.cs` (propósito), `Domain/MediaOutcome.cs`, `Services/MediaService.cs` y `Services/SubidaImagenService.cs` (resultados y tope), `Dtos/ImagenesDtos.cs` (`ImagenConfirmadaResponse` con `url` omitida si es nula).
- `tests/UnitTest/Media/Spec062FotosPrivadasTests.cs`, `tests/IntegrationTest/Media/Spec062FotosPrivadasHttpTests.cs` y `Spec062FotosPrivadasFlujoTests.cs` (con Azurite y MongoDB reales) y `tests/ContractTest/Spec062ContractTests.cs`. La spec prevé además `SecurityTest/Media/` y `IntegrationTest/Requests/Spec020FotosPrivadasTests`; el trazador solo mira el ID `CA_062_NN` en el nombre.
- `docs/openapi.v1.json` (con `scripts/export_openapi.py`), `docs/endpoints.md`, `docs/rate-limit-matrix.md` y una entrada en `docs/memoria/`.
- Las specs 032 y 058 se enmiendan por separado (su firma es de una persona).

## Dependencias
- Specs 013 (flujo privado y moderación), 020 y 020b (uso de archivos y enlaces de lectura), 031 (moderación), 032 (flujo público y códigos de error) y 058 (colección `archivos` y tope de 10 pendientes).
- Código ya en `sprint-05`: `MediaService`, `MongoMediaFileStore`, `AlmacenBlob`, `IMediaApi`. Sin dependencias nuevas.
- Las pruebas con Azurite y MongoDB reales corren en el CI; en local piden Docker.

## Orden y paralelismo
1. Propósito y validador (T-01) y traductor de resultados con `limit_exceeded` (T-02), en paralelo.
2. Despacho de `solicitud` en el controlador (T-03) y confirmación privada (T-04).
3. Flujo completo con Azurite y MongoDB, incluida la creación de la solicitud con el `id` (T-05) y seguridad negativa y registros (T-06).
4. Contrato y documentación (T-07), gates (T-08) y la distinción `moderation_unavailable` frente a `storage_unavailable` (T-09).

## Verificación
- `python scripts/sdd_lint.py --trace 062` sin faltantes (CA-01 a CA-10); gates de `AGENTS.md §5`; `docs/memoria/` al día.
- Par revisor y `security-reviewer` (hay SAS y fotos privadas): los hace una persona.
