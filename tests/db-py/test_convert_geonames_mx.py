#!/usr/bin/env python3
"""db/scripts/convert_geonames_mx.py: las rutas de la línea de comandos quedan dentro del repositorio o de la carpeta temporal.

Uso:  python tests/db-py/test_convert_geonames_mx.py
"""
from __future__ import annotations

import gzip
import subprocess
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "db" / "scripts" / "convert_geonames_mx.py"
ROW = "\t".join(["MX", "42800", "Centro", "Hidalgo", "13", "Tula de Allende", "076", "", "", "20.0547", "-99.3405", "1"])


def run(source: str, output: str) -> subprocess.CompletedProcess[str]:
    return subprocess.run([sys.executable, "-I", str(SCRIPT), source, output, "--fecha", "2026-12-02"],
                          capture_output=True, text=True, cwd=ROOT, timeout=60)


def make_zip(folder: Path) -> Path:
    path = folder / "MX.zip"
    with zipfile.ZipFile(path, "w") as archive:
        archive.writestr("MX.txt", ROW + "\n")
    return path


class ConvertGeonamesPathsTest(unittest.TestCase):
    def test_converts_between_files_of_the_temporary_folder(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            output = Path(folder) / "salida.tsv.gz"
            result = run(str(make_zip(Path(folder))), str(output))
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertIn("filas escritas: 1; descartadas: 0", result.stdout)
            self.assertIn("42800\tCentro\tTula de Allende", gzip.decompress(output.read_bytes()).decode("utf-8"))

    def test_rejects_an_output_outside_the_allowed_folders(self) -> None:
        outside = Path(ROOT.anchor) / "knock-fuera-del-repositorio.tsv.gz"
        with tempfile.TemporaryDirectory() as folder:
            result = run(str(make_zip(Path(folder))), str(outside))
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("ruta fuera del repositorio", result.stderr)
        self.assertFalse(outside.exists())

    def test_rejects_an_input_that_climbs_out_of_the_repository(self) -> None:
        climbing = "../" * 40 + "knock-fuera-del-repositorio.zip"
        with tempfile.TemporaryDirectory() as folder:
            output = Path(folder) / "salida.tsv.gz"
            result = run(climbing, str(output))
            self.assertFalse(output.exists())
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("ruta fuera del repositorio", result.stderr)


if __name__ == "__main__":
    unittest.main()
