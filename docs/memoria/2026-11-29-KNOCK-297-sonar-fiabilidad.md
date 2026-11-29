# Fiabilidad según SonarCloud (KNOCK-297)

## Qué cambió
`sort()` con comparador explícito en `db/entrega.js` y `db/relleno/tecnicos-busqueda.js`; `Number.parseInt`; barras finales sin expresión regular en `entrega.js` y en dos scripts de k6; expresiones regulares sin cuantificadores solapados en `check_coverage`, `check_exceptions`, `pin_actions`, `codemap`, `memoria` y `sdd_sign_amendments`; `[[ ]]` en los tres humos de shell; `cmd_inventory` y el `main` de `ai_review` dejan de devolver siempre 0. Nueva carpeta `tests/db-js/` (`node --test`), ejecutada en el job de gobierno.

## Por qué
SonarCloud (28-nov): `javascript:S2871`, `S7773`, `S8786`, `python:S8786`, `S5850`, `S3516` y `shell:S7688`. Los `sort()` ordenaban solo texto, así que no producían un resultado erróneo; el comparador conserva el mismo orden (por unidades de código).

## A evitar
No poner dos cuantificadores seguidos que puedan consumir los mismos caracteres (`\s*x?\s*`, `[^x]*?\s*y`). Al tocar las expresiones de `codemap.py`, comparar la salida generada antes y después: debe ser idéntica. No usar `localeCompare` donde el orden afecta una serialización comparada.
