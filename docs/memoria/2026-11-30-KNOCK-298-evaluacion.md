# KNOCK-298 · Evaluación del backend al 30 de noviembre

## Qué cambió

- `docs/EVALUACION.md` se rehízo sobre `sprint-05` (`5adb844c`): estado de dev comprobado en vivo, recursos de IA, SonarCloud de `main`, endpoints, trazabilidad por spec y cifras de pruebas.
- Nueva sección «Pendiente de `main`». Se retiró la medición de endpoints por búsqueda de la ruta literal.

## Por qué

- El documento era del 26-nov y ya no coincidía: secret scanning, SonarCloud, HSTS, Content Safety, specs y contratos cambiaron desde entonces.

## A evitar

- Presentar como desplegado lo que está en `sprint-05`: la imagen de dev sigue en `7087f375`.
- Leer «con prueba» de `sdd_lint --trace` como cobertura del criterio: solo busca el nombre del caso en las pruebas.
- Repetir las cifras sin la corrida y el commit de donde salen.
