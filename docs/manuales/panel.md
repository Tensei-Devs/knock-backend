# Manual del panel interno

Borrador para revisión del equipo sobre `sprint-05`.

En `sprint-05` el panel ya incluye la entrada con permisos y doble factor, las colas de verificaciones y reportes, y la gestión de oficios y lista de espera, además de la pantalla de inicio. Para abrirlo en local, ejecuta `npm ci` y `npm start` desde `panel/` en el repositorio frontend. Abre `http://localhost:4200`.

Las operaciones de verificación, revisión de reportes y gestión del catálogo requieren pantallas conectadas, sesión de personal, doble factor y los permisos de la operación. Antes de documentar estos recorridos con capturas, verifica qué rutas están habilitadas en el entorno autorizado. La especificación del backend describe los permisos y la auditoría. [Panel de revisión](../../specs/053-panel-de-revision/spec.md) · [Catálogo](../../specs/045-catalogos-y-lista-de-espera/spec.md).

## Capturas pendientes

No se agregan capturas inventadas. Faltan:

- **Inicio del panel** de `sprint-05`: se puede tomar en local con `npm start` y datos ficticios, sin sesión.
- **Pantallas operativas** (verificaciones, reportes y catálogo): requieren un entorno autorizado con la API conectada, una cuenta de personal con el permiso de la operación, doble factor y, para ver las fotos de verificación, que el backend entregue el archivo descifrado. Sin eso, una captura no probaría el recorrido real.

Cuando exista ese entorno, se toman con cuentas ficticias y sin datos personales ni credenciales visibles.
