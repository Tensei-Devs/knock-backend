# KNOCK-266 · Evaluación del backend y registro de versiones al 1 de diciembre

## Qué cambió

- `docs/EVALUACION.md` pasa a `sprint-05` en `5af3f64b`, con dev en `fb710d09` y `main` en `7999c4ea` (sin desplegar). Cifras nuevas de pruebas (6132), cobertura del CI (76.2 % y 66.7 %), SonarCloud de `fb710d09`, endpoints, trazabilidad y avance (PR fusionados y Jira).
- `docs/VERSIONES_DESPLEGADAS.md` agrega las filas de `7087f375` (28-nov) y `fb710d09` (30-nov) y deja `7999c4ea` como pendiente de desplegar.

## Por qué

- El documento del 30-nov decía que dev estaba en `7087f375` y que la moderación, App Check y la sugerencia con foto no estaban desplegadas; ya están en la imagen `fb710d09`.

## A evitar

- Dar por desplegado lo que está en `main`: el push de `7999c4ea` no lanzó `ci-deploy`.
- Comparar la cobertura del CI (76.2 %) con la de SonarCloud (90.2 %): son mediciones distintas.
- Escribir una cifra sin la corrida o el comando de donde sale; lo que no se midió dice «sin medir».
