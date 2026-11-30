# 2026-11-29 · KNOCK-79 · Encabezados del PUT de las fotos de verificación

## Qué cambió
La respuesta 201 de `POST /api/v1/me/verificacion` agrega `encabezados` a cada foto (`x-ms-blob-type: BlockBlob`). Contratos de Identidad y público regenerados.

## Por qué
Sin ese encabezado Azure Blob responde 400 al `PUT` y la app no podía subir ninguna foto. Se copia el campo de la spec 032. La enmienda de la spec 025 queda sin firmar.

## A evitar
Agregar `Content-Type` aquí: la creación no conoce el formato de cada foto.
