# Scripts de CI con rutas y rangos validados (KNOCK-297)

## Qué cambió
Nuevo `scripts/ci/rutas_seguras.py` (`ruta_segura`, `rango_seguro`) con sus pruebas. `branch_rules.py` valida `--file` y `--body-file` (dentro del repo o del directorio de git, que es donde un worktree deja `COMMIT_EDITMSG`) y el rango de `commits`, y la llamada a `git log` termina con `--`. `merge_openapi.py` valida sus cuatro rutas. `export_backlog_md.py` exige un `.csv` real y una carpeta real (sus fuentes viven fuera del repo, por eso no se limita a él). `knock_guard.py` ya no cae a `/tmp`: usa el directorio de git (también en un worktree, donde `.git` es un archivo) o `~/.cache/knock-guard`, con permisos 0700.

## Por qué
SonarCloud (28-nov) marcó `pythonsecurity:S8707` (7), `S8705` (1) y `python:S5443` (2) en el backend. Son argumentos de línea de comandos que llegaban sin validar a lecturas de archivo, a `git log` o a un directorio compartido.

## A evitar
No volver a leer rutas de `argparse` sin pasarlas por `ruta_segura`. No pasar a `git` un valor del usuario sin `--` al final. No usar `/tmp` ni `TMPDIR` para estado persistente. Si los scripts se centralizan con el frontend, llevar `rutas_seguras.py` junto con ellos.
