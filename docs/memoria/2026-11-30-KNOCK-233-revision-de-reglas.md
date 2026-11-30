# KNOCK-233 · Revisión del estado real de los rulesets

## Qué cambió

`docs/ci/rulesets-propuesta.md` deja de declararse «propuesta, sin aplicar» y agrega la revisión del 2026-11-30 con lo que la API de GitHub devuelve para el ruleset `proteger-main` (id 27811651): `deletion`, `non_fast_forward` y `required_status_checks` con `gate`. La regla de pull request con 1 aprobación, la revisión de Copilot y los rulesets de `develop` y de las etiquetas no están activos. `.github/rulesets/` no se toca.

## Por qué

El documento describía una propuesta y los JSON prometían reglas que GitHub no aplica. Leerlos como estado actual hacía creer que un PR no se puede fusionar sin aprobación, cuando el servidor solo espera `gate`.

## A evitar

- Editar `.github/rulesets/` desde un cambio de documentación: es zona protegida y la importación la hace una persona con rol de administrador.
- Volver a escribir «sin aplicar»: `gate` sí está exigido en `main`.
