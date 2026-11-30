# KNOCK-113 · Manuales de cliente y técnico para los recorridos de la app

## Qué cambió

`docs/manuales/cliente.md` y `docs/manuales/tecnico.md` se reescribieron para los recorridos reales: pedir servicio con fotos, comparar y elegir cotización, cancelar, cotizar, revisar visitas y cerrar. Se agregaron tres capturas de las pantallas de Flutter en `docs/manuales/capturas/`, generadas con pruebas de widget y datos ficticios. `docs/manuales/panel.md` deja de decir «Capturas pendientes» sin detalle: describe el panel de `sprint-05` y enumera las capturas que faltan y por qué. `docs/manuales/tecnico-del-sistema.md` hace lo mismo con las capturas del entorno local y del CI.

## Por qué

Los manuales describían pasos que la app ya no sigue y no tenían imágenes. Las capturas se generan desde las pantallas del repositorio para no mostrar datos reales ni depender de un emulador.

## A evitar

- Tomar las capturas como validación en emulador: el emulador local falló por bloqueo de snapshot; lo que se validó es el render de Flutter con datos ficticios.
- Inventar capturas del panel: las operativas necesitan un entorno autorizado, sesión de personal, doble factor y permisos.
