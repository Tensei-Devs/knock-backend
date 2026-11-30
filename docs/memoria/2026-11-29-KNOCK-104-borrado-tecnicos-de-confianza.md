# KNOCK-104 · La eliminación de la cuenta borra los técnicos de confianza (spec 039, R-25)

## Qué cambió

- Al consumir `CuentaEliminada`, Mercado borra la lista de técnicos de confianza de la persona (puerto `ITrustedTechniciansEraser`, lo implementa el módulo Trust).
- La prueba de integración de CA-039-38 comprueba que se borra solo la lista de esa persona y que repetir el evento no falla.

## Por qué

- Al revisar la página de eliminación de cuenta contra el código, la lista seguía guardada después de eliminar la cuenta, aunque la página promete borrarla.

## A evitar

- Guardar datos de la persona en un módulo de Mercado sin registrar su borrado en `AccountDataService`: la eliminación se da por hecha y quedan.

## Verificación

- Build sin advertencias, formato, unitarias, arquitectura y contrato en verde; `sdd_lint.py`, `codemap.py --check` y `memoria.py --check` en verde. La integración corre en el CI.
