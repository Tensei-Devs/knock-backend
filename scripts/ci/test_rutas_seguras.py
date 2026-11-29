#!/usr/bin/env python3
"""Pruebas de scripts/ci/rutas_seguras.py: rutas dentro del repositorio y rangos de git sin opciones.

Uso: python scripts/ci/test_rutas_seguras.py (sin dependencias).
"""
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import rutas_seguras  # noqa: E402


class RutaSeguraTests(unittest.TestCase):
    def test_relative_path_inside_the_repo_is_accepted(self) -> None:
        self.assertEqual((rutas_seguras.ROOT / "docs" / "a.json").resolve(), rutas_seguras.ruta_segura("docs/a.json"))

    def test_parent_traversal_is_rejected(self) -> None:
        with self.assertRaises(SystemExit):
            rutas_seguras.ruta_segura("../fuera.txt")
        with self.assertRaises(SystemExit):
            rutas_seguras.ruta_segura("docs/../../fuera.txt")

    def test_absolute_path_outside_is_rejected_and_inside_is_accepted(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            outside = Path(tmp) / "x.txt"
            with self.assertRaises(SystemExit):
                rutas_seguras.ruta_segura(str(outside))
            self.assertEqual(outside.resolve(), rutas_seguras.ruta_segura(str(outside), (rutas_seguras.ROOT, Path(tmp))))
        inside = rutas_seguras.ROOT / "README.md"
        self.assertEqual(inside.resolve(), rutas_seguras.ruta_segura(str(inside)))


class RangoSeguroTests(unittest.TestCase):
    def test_simple_ranges_are_accepted(self) -> None:
        for valor in ("HEAD", "origin/sprint-05..HEAD", "a...b", "main~3..main", "feature/KNOCK-1-x"):
            self.assertEqual(valor, rutas_seguras.rango_seguro(valor))

    def test_option_like_or_malformed_ranges_are_rejected(self) -> None:
        for valor in ("", "--output=x", "-p", "a..-b", "a..b..c", "a b", "a;b", "$(x)", "a..", "..b"):
            with self.subTest(valor=valor), self.assertRaises(SystemExit):
                rutas_seguras.rango_seguro(valor)


if __name__ == "__main__":
    unittest.main()
