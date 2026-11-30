# 2026-11-30 · KNOCK-79 · Almacenamiento de las fotos de verificación en Terraform (spec 025, R-08)

## Qué cambió
`deploy/infra` (módulo compartido) crea en la cuenta privada los contenedores `verificaciones-cuarentena` (ciclo de vida de 1 día) y `verificaciones`, y publica sus ids. En `deploy/apps`, `enable_verification_storage` (apagado) agrega `Verificacion__Blob__Habilitado` y `Verificacion__Blob__CuentaUrl` a Identidad y le da `Storage Blob Data Contributor` solo sobre esos dos contenedores; `Storage Blob Delegator` ya existía. Se corrigió el comentario de `curp-kek`: el import exige el id con versión. Sin aplicar en Azure.

## Por qué
El cliente de Blob ya estaba en el código, pero no había contenedores ni permisos en Terraform, así que el interruptor no se podía encender.

## A evitar
No poner estos contenedores en la cuenta pública ni dar el rol sobre toda la cuenta. No agregar ciclo de vida a `verificaciones`: lo borra la purga de la spec 057. No importar `curp-kek` con el id sin versión (el proveedor lo rechaza) ni aplicar si el plan reemplaza la llave. No dar por cumplido «cada acceso se registra» (ADR-007): se audita quién abre una verificación, no cada descarga del blob. No esperar que el panel muestre las fotos: hoy el enlace entrega el archivo cifrado. Recordar que el borrado suave de la cuenta (7 días) también retiene la cuarentena sin cifrar.
