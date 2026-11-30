#!/usr/bin/env python3
"""Pruebas de scripts/ci/rutas_seguras.py: rutas dentro del repositorio y rangos de git sin opciones.

Uso: python scripts/ci/test_rutas_seguras.py (sin dependencias).
"""
from __future__ import annotations

import base64
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import branch_rules  # noqa: E402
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


def run_script(script: str, *args: str, env: dict[str, str] | None = None) -> subprocess.CompletedProcess:
    return subprocess.run([sys.executable, str(rutas_seguras.ROOT / script), *args], capture_output=True, text=True,
                          encoding="utf-8", errors="replace", env={**os.environ, "PYTHONIOENCODING": "utf-8", **(env or {})}, check=False)


class ScriptArgumentTests(unittest.TestCase):
    def test_dast_session_file_is_only_written_inside_the_repo(self) -> None:
        env = {"CI_JWT_KEY": base64.b64encode(os.urandom(32)).decode()}
        with tempfile.TemporaryDirectory() as outside, tempfile.TemporaryDirectory(dir=rutas_seguras.ROOT) as inside:
            target = Path(outside) / "sesion.json"
            rejected = run_script("tests/smoke/dast_sesion.py", str(target), env=env)
            self.assertNotEqual(0, rejected.returncode)
            self.assertFalse(target.exists())
            self.assertNotIn("add-mask", rejected.stdout)
            accepted = run_script("tests/smoke/dast_sesion.py", str(Path(inside) / "sesion.json"), env=env)
            self.assertEqual(0, accepted.returncode, accepted.stderr)
            self.assertTrue((Path(inside) / "sesion.json").exists())

    def test_merged_contract_is_not_written_outside_the_repo(self) -> None:
        inputs = ("--market", "docs/openapi.v1.json", "--identity", "docs/openapi.identity.v1.json",
                  "--messaging", "docs/openapi.messaging.v1.json")
        with tempfile.TemporaryDirectory() as outside:
            target = Path(outside) / "openapi.json"
            rejected = run_script("scripts/ci/merge_openapi.py", *inputs, "--output", str(target))
            self.assertNotEqual(0, rejected.returncode)
            self.assertIn("ruta fuera del repositorio", rejected.stderr)
            self.assertFalse(target.exists())

    def test_commit_range_reaches_git_through_stdin_and_selects_only_its_commits(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            def git(*args: str) -> None:
                subprocess.run(["git", "-c", "user.email=t@t", "-c", "user.name=t", "-c", "core.hooksPath=/dev/null", *args],
                               cwd=tmp, capture_output=True, check=True)

            git("init", "-q", "-b", "main")
            git("commit", "-q", "--allow-empty", "-m", "mensaje base sin formato")
            git("tag", "base")
            git("commit", "-q", "--allow-empty", "-m", "otro mensaje sin formato")
            with mock.patch.object(branch_rules, "ROOT", Path(tmp)):
                for rango in ("base..HEAD", "base...HEAD"):
                    errors = branch_rules.check_commits(rango)
                    self.assertEqual(1, len(errors), errors)
                    self.assertIn("otro mensaje sin formato", errors[0])
                self.assertEqual([], branch_rules.check_commits("HEAD..HEAD"))


if __name__ == "__main__":
    unittest.main()
