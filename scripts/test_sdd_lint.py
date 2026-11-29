#!/usr/bin/env python3
"""Pruebas mínimas del estado «Reemplazada» de sdd_lint.py. Uso: python scripts/test_sdd_lint.py (sin dependencias; no corre en el CI)."""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sdd_lint  # noqa: E402


class ReplacedStateTests(unittest.TestCase):
    def test_header_line_replaced_is_accepted(self) -> None:
        text = "> **Estado:** Reemplazada (por TT-BD-06)\n\n## 8\nTexto.\n"
        self.assertTrue(sdd_lint.is_replaced(sdd_lint.spec_state(text)))

    def test_body_that_quotes_the_state_does_not_replace_the_header(self) -> None:
        text = "> **Estado:** Aprobada\n\n## 8\nPasará a **Estado:** Reemplazada (por TT-BD-06) cuando se fusione.\n"
        self.assertEqual("Aprobada", sdd_lint.spec_state(text))
        self.assertFalse(sdd_lint.is_replaced(sdd_lint.spec_state(text)))

    def test_state_with_extra_characters_is_not_replaced(self) -> None:
        for state in ("Reemplazadaxyz", "Reemplazada por TT-BD-06", "Reemplazada (por algo)", "reemplazada"):
            self.assertFalse(sdd_lint.is_replaced(state), state)

    def test_plain_replaced_and_missing_state(self) -> None:
        self.assertTrue(sdd_lint.is_replaced("Reemplazada"))
        self.assertFalse(sdd_lint.is_replaced(None))


class NumberedSpecTests(unittest.TestCase):
    def test_numbered_folders_are_recognised(self) -> None:
        self.assertTrue(sdd_lint.NUMBERED.match("003-bases-de-datos-mongodb-y-redis"))
        self.assertFalse(sdd_lint.NUMBERED.match("TT-BD-06-catalogo"))
        self.assertFalse(sdd_lint.NUMBERED.match("_legacy"))

    def test_cases_are_the_ca_criteria_of_the_spec(self) -> None:
        text = "## 4. Criterios de aceptación\n- **CA-01:** Dado A.\n- **CA-02:** Dado B.\nTexto con **CA-09:** en medio.\n"
        self.assertEqual(["CA-01", "CA-02"], sdd_lint.numbered_cases(text))

    def test_a_test_must_cite_the_case_with_the_spec_number(self) -> None:
        self.assertEqual(["CA_003_01"], sdd_lint.needles("CA-01", "003"))
        self.assertEqual(["TC_HU_001_01"], sdd_lint.needles("TC-HU-001-01", None))

    def test_a_bare_case_name_does_not_cover_a_numbered_spec(self) -> None:
        # Antes `CA_01` suelto daba por cubierta cualquier spec con un CA-01: falso verde.
        corpus = "def test_x_CA_01(): ...".replace("-", "_")
        self.assertFalse(any(n in corpus for n in sdd_lint.needles("CA-01", "006")))
        self.assertTrue(any(n in "def test_x_CA_006_01(): ..." for n in sdd_lint.needles("CA-01", "006")))


class RootBugSpecTests(unittest.TestCase):
    """KNOCK-261: la traza encuentra las specs BUG-NNN-* de la raíz de specs/, que antes daban «no existe»."""

    def setUp(self) -> None:
        import tempfile

        self.tmp = tempfile.TemporaryDirectory()
        root = Path(self.tmp.name)
        folder = root / "specs" / "BUG-003-el-gateway-expone-server"
        folder.mkdir(parents=True)
        (folder / "spec.md").write_text("> **Estado:** Aprobada" + chr(10) * 2 + "| TC-BUG-003-01 | Dado A | Gateway_TC_BUG_003_01 |" + chr(10), encoding="utf-8")
        (root / "specs" / "_legacy").mkdir()
        (root / "specs" / "015-registro").mkdir()
        tests = root / "tests"
        tests.mkdir(parents=True)
        (tests / "Bug003Tests.cs").write_text(
            "public class Bug003Tests { public void Gateway_TC_BUG_003_01() {} }", encoding="utf-8"
        )
        self.old_root, self.old_specs = sdd_lint.ROOT, sdd_lint.SPECS
        sdd_lint.ROOT, sdd_lint.SPECS = root, root / "specs" / "_legacy"

    def tearDown(self) -> None:
        sdd_lint.ROOT, sdd_lint.SPECS = self.old_root, self.old_specs
        self.tmp.cleanup()

    def test_root_dirs_lists_bug_specs_but_not_numbered_ones(self) -> None:
        self.assertEqual(["BUG-003-el-gateway-expone-server"], [d.name for d in sdd_lint.root_dirs()])

    def test_trace_finds_a_bug_spec_in_the_specs_root(self) -> None:
        import contextlib
        import io

        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = sdd_lint.trace("BUG-003")
        self.assertEqual(0, code, out.getvalue())
        self.assertNotIn("no existe", out.getvalue())

    def test_trace_still_fails_for_a_spec_that_does_not_exist(self) -> None:
        import contextlib
        import io

        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = sdd_lint.trace("BUG-099")
        self.assertEqual(1, code)
        self.assertIn("no existe", out.getvalue())


class TraceNumberedSpecTests(unittest.TestCase):
    """KNOCK-266: --trace no debe dar OK falso para specs numeradas."""

    def setUp(self) -> None:
        import tempfile

        self.tmp = tempfile.TemporaryDirectory()
        root = Path(self.tmp.name)
        (root / "specs" / "_legacy").mkdir(parents=True)
        self.old_root, self.old_specs = sdd_lint.ROOT, sdd_lint.SPECS
        sdd_lint.ROOT, sdd_lint.SPECS = root, root / "specs" / "_legacy"

    def tearDown(self) -> None:
        sdd_lint.ROOT, sdd_lint.SPECS = self.old_root, self.old_specs
        self.tmp.cleanup()

    def _make_spec(self, number: str, cases_text: str) -> None:
        folder = sdd_lint.ROOT / "specs" / f"{number}-tema"
        folder.mkdir(parents=True)
        spec_text = "> **Estado:** Aprobada\n\n## 4. Criterios de aceptación\n" + cases_text + "\n"
        (folder / "spec.md").write_text(spec_text, encoding="utf-8")

    def _make_test(self, name: str, content: str) -> None:
        tests = sdd_lint.ROOT / "tests"
        tests.mkdir(parents=True)
        (tests / f"{name}.cs").write_text(content, encoding="utf-8")

    def _trace(self, spec_id: str) -> tuple[int, str]:
        import contextlib
        import io

        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = sdd_lint.trace(spec_id)
        return code, out.getvalue()

    def test_zero_cases_fails(self) -> None:
        self._make_spec("006", "")
        self._make_test("Dummy", "class Dummy {}")
        code, output = self._trace("006")
        self.assertEqual(1, code, output)
        self.assertIn("no tiene casos", output.lower())

    def test_bare_case_name_without_spec_number_fails(self) -> None:
        """CA_01 suelto no cubre CA-01 de la spec 006."""
        self._make_spec("006", "- **CA-01:** Dado A.\n")
        self._make_test("Spec006Tests", "public class Spec006Tests { public void CA_01() {} }")
        code, output = self._trace("006")
        self.assertEqual(1, code, output)
        self.assertIn("CA-01", output)
        self.assertIn("FALTA", output)

    def test_substring_match_is_not_a_cover(self) -> None:
        """CA_006_01 no debe coincidir dentro de CA_006_010."""
        self._make_spec("006", "- **CA-01:** Dado A.\n")
        self._make_test("Spec006Tests", "public class Spec006Tests { public void CA_006_010() {} }")
        code, output = self._trace("006")
        self.assertEqual(1, code, output)
        self.assertIn("FALTA", output)

    def test_case_with_letter_is_recognized(self) -> None:
        """CA-E01 y CA-08a deben ser casos válidos."""
        self._make_spec("010", "- **CA-E01:** Dado A.\n- **CA-08a:** Dado B.\n")
        self._make_test(
            "Spec010Tests",
            "public class Spec010Tests { public void CA_010_E01() {} public void CA_010_08a() {} }",
        )
        code, output = self._trace("010")
        self.assertEqual(0, code, output)
        self.assertIn("CA-E01", output)
        self.assertIn("CA-08a", output)
        self.assertNotIn("FALTA", output)

    def test_other_definition_formats_are_recognized(self) -> None:
        """Formatos de las specs 020, 054 y 059: paréntesis dentro o fuera de la negrita y viñetas con sangría."""
        self._make_spec(
            "059",
            "- **CA-01** (HU-047 CA1): Dado A.\n- **CA-24 (agregado después, HU-026 CA1):** Dado B.\n"
            "  - **CA-26:** Dado C.\n- **CA-09 se lee:** cita, no define.\n",
        )
        self._make_test("Spec059Tests", "public class Spec059Tests { public void CA_059_01() {} public void CA_059_24() {} }")
        code, output = self._trace("059")
        self.assertEqual(1, code, output)
        self.assertIn("| CA-26 | FALTA |", output)
        self.assertIn("| CA-24 | OK |", output)
        self.assertNotIn("CA-09", output)

    def test_numbered_spec_with_tc_rows_is_checked(self) -> None:
        """La spec 057 define sus casos como TC-HU-NNN-NN."""
        self._make_spec("057", "| TC-HU-068-01 | Dado A |\n| TC-HU-068-02 | Dado B |\n")
        self._make_test("Spec057Tests", "public class Spec057Tests { public void X_TC_HU_068_01() {} }")
        code, output = self._trace("057")
        self.assertEqual(1, code, output)
        self.assertIn("| TC-HU-068-01 | OK |", output)
        self.assertIn("| TC-HU-068-02 | FALTA |", output)

    def test_missing_case_fails(self) -> None:
        self._make_spec("006", "- **CA-01:** Dado A.\n")
        self._make_test("Spec006Tests", "public class Spec006Tests { }")
        code, output = self._trace("006")
        self.assertEqual(1, code, output)
        self.assertIn("FALTA", output)


class TraceLegacyHuSpecTests(unittest.TestCase):
    """KNOCK-266: --trace reconoce TC-HU-NNN-NN."""

    def setUp(self) -> None:
        import tempfile

        self.tmp = tempfile.TemporaryDirectory()
        root = Path(self.tmp.name)
        folder = root / "specs" / "_legacy" / "HU-001-login"
        folder.mkdir(parents=True)
        (folder / "spec.md").write_text(
            "> **Estado:** Aprobada" + chr(10) * 2 + "| TC-HU-001-01 | Dado A | Identity_TC_HU_001_01 |" + chr(10),
            encoding="utf-8",
        )
        (root / "tests").mkdir(parents=True)
        self.old_root, self.old_specs = sdd_lint.ROOT, sdd_lint.SPECS
        sdd_lint.ROOT, sdd_lint.SPECS = root, root / "specs" / "_legacy"

    def tearDown(self) -> None:
        sdd_lint.ROOT, sdd_lint.SPECS = self.old_root, self.old_specs
        self.tmp.cleanup()

    def test_trace_finds_hu_case(self) -> None:
        import contextlib
        import io

        (sdd_lint.ROOT / "tests" / "Spec001Tests.cs").write_text(
            "public class Spec001Tests { public void Identity_TC_HU_001_01() {} }", encoding="utf-8"
        )
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = sdd_lint.trace("HU-001")
        self.assertEqual(0, code, out.getvalue())
        self.assertIn("TC-HU-001-01", out.getvalue())

    def test_substring_hu_case_is_not_a_cover(self) -> None:
        import contextlib
        import io

        (sdd_lint.ROOT / "tests" / "Spec002Tests.cs").write_text(
            "public class Spec002Tests { public void TC_HU_001_010() {} }", encoding="utf-8"
        )
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = sdd_lint.trace("HU-001")
        self.assertEqual(1, code, out.getvalue())
        self.assertIn("FALTA", out.getvalue())


class FindSpecTests(unittest.TestCase):
    DIRS = [Path("001-arquitectura"), Path("010-cache"), Path("015-registro")]

    def test_a_numeric_id_needs_exactly_three_digits(self) -> None:
        self.assertEqual("015-registro", sdd_lint.find_spec(self.DIRS, "015").name)
        for ambiguous in ("0", "00", "01", "1", "15", "0151"):
            self.assertIsNone(sdd_lint.find_spec(self.DIRS, ambiguous), ambiguous)

    def test_a_non_numeric_id_still_matches_by_prefix(self) -> None:
        self.assertEqual(Path("HU-001-login"), sdd_lint.find_spec([Path("HU-001-login")], "HU-001"))


if __name__ == "__main__":
    unittest.main()
