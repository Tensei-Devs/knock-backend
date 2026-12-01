# KNOCK-79 y KNOCK-86 · El panel ve las fotos de verificación descifradas (VER-06)

## Qué cambió

- Nueva ruta `GET /api/v1/admin/verificaciones/{id}/fotos/{tipo}` (VER-06): descifra la foto en el servidor (llave de datos desenvuelta con Key Vault, AES-256-GCM) y la entrega en memoria como `image/jpeg` o `image/png` con `Cache-Control: private, no-store`.
- VER-04 ya no entrega un enlace SAS al archivo cifrado: `fotos[].url` es la ruta de VER-06 con `vence` y `firma` (HMAC-SHA256 con la llave de la spec 009 sobre persona del panel, verificación, tipo y vencimiento de 5 minutos). `PhotoTicketSigner` no guarda nada.
- VER-06 revisa el enlace y el estado antes de tocar la foto, escribe la auditoría `verificacion_foto_vista` (quién la vio, `{id}:{tipo}`) y solo entonces descifra; sin auditoría no hay foto (503 `audit_unavailable`). Bloquea a la persona verificada (D-05), responde 410 con la verificación decidida o la llave destruida.
- Puerto `IVerificationPhotoLinks` reemplazado por `IVerificationPhotoReader`; `TrustVerificationPhotoReader` y `VerificationStore.FindWrappedKeyAsync` (única lectura de la llave envuelta fuera de `FindOwnedAsync`).

## Por qué

- El enlace anterior entregaba el archivo cifrado y el panel no podía mostrar nada; la spec 053 R-17 pide enlaces de 5 minutos y que quede quién los abrió. Descifrar en el servidor con respuesta de corta vida es lo más simple sin dar a un navegador la llave ni un SAS al blob.

## A evitar

- Escribir la foto en disco, en caché, en registros o en la auditoría (ni el enlace): la auditoría guarda solo `{id}:{tipo}`.
- Quitar la revisión de la firma: el enlace acota tiempo y destino, no sustituye el token, el permiso ni el doble factor.
- Dar a `PhotoTicketSigner` otra llave o usar el mismo prefijo `panel-foto-v1` para otra cosa.

## Pendiente de validación de José

- Enmienda 2026-11-30 de la spec 053 (VER-06, R-26 a R-29, CA-F01 a CA-F09), sin firma: el código vale desde que se firme.
- VER-06 comparte la política `panel-decision` (30 por minuto por sesión): abrir y ver tres fotos son cuatro peticiones.
- Las pruebas de integración y de seguridad de VER-06 solo corren en CI (necesitan MongoDB, Redis y Azurite).
