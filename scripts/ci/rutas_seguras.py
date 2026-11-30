#!/usr/bin/env python3
"""Validación de argumentos de línea de comandos que llegan a archivos o a `git` (SonarCloud S8707 y S8705).

- `ruta_segura`: resuelve la ruta y exige que quede dentro del repositorio (o de otra raíz permitida), para que un `..` o una
  ruta absoluta ajena no lea ni escriba fuera.
- `rango_seguro`: acepta solo un rango de revisiones simple (`a`, `a..b`, `a...b`) que no empiece con guion, para que nunca se
  interprete como opción de `git`. El valor se pasa a `git` por la entrada estándar (`--stdin`) o, si va como argumento, seguido de `--`.
"""
from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
REVISION = re.compile(r"\A[\w./^~@-]+\Z")


def ruta_segura(valor: str | Path, raices: tuple[Path, ...] | None = None) -> Path:
    """Devuelve la ruta resuelta si cae dentro de alguna raíz permitida (por defecto, el repositorio); si no, termina con error."""
    permitidas = tuple(r.resolve() for r in (raices or (ROOT,)))
    ruta = (permitidas[0] / valor).resolve()
    if not any(ruta.is_relative_to(r) for r in permitidas):
        raise SystemExit(f"ruta fuera del repositorio: {valor}")
    return ruta


def rango_seguro(valor: str) -> str:
    """Devuelve el rango si es `rev`, `rev..rev` o `rev...rev` con revisiones sin guion inicial; si no, termina con error."""
    if not isinstance(valor, str) or not valor:
        raise SystemExit("rango inválido: vacío")
    partes = valor.split("...") if "..." in valor else valor.split("..")
    if len(partes) > 2 or any(p.startswith("-") or not REVISION.match(p) for p in partes):
        raise SystemExit(f"rango inválido: {valor}")
    return valor
