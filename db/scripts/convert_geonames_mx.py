#!/usr/bin/env python3
"""Convierte el volcado de códigos postales de GeoNames para México al archivo compacto que lee db/relleno/colonias-geonames.js.

Fuente: https://download.geonames.org/export/zip/MX.zip · Licencia CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/):
la atribución a GeoNames (https://www.geonames.org) es obligatoria.

Uso:  python -I db/scripts/convert_geonames_mx.py <ruta a MX.zip> <salida .tsv.gz> --fecha AAAA-MM-DD
Las dos rutas deben quedar dentro del repositorio (las relativas parten de su raíz) o de la carpeta temporal.

El volcado es un dato externo: solo se lee el miembro MX.txt en memoria (nada se descomprime al disco), cada fila se valida y las
que no cumplen se descartan y se cuentan. La salida es determinista: mismas entradas, mismos bytes.
"""
from __future__ import annotations

import argparse
import gzip
import hashlib
import re
import sys
import tempfile
import unicodedata
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts" / "ci"))
from rutas_seguras import ROOT, ruta_segura  # noqa: E402

MEMBER = "MX.txt"
MAX_MEMBER_BYTES = 64 * 1024 * 1024
COLUMNS = 12
POSTAL_CODE = re.compile(r"[0-9]{5}")
COORDINATE = re.compile(r"-?[0-9]{1,3}(\.[0-9]{1,8})?")
FORBIDDEN = set("<>{}$\\")


def valid_name(text: str, limit: int) -> bool:
    return 0 < len(text) <= limit and text == text.strip() and not any(c in FORBIDDEN or unicodedata.category(c).startswith("C") for c in text)


def convert(rows: list[str]) -> tuple[list[tuple[str, str, str, str, str]], int]:
    """Devuelve las filas (cp, nombre, municipio, latitud, longitud) válidas, sin repetir y ordenadas, y cuántas se descartaron."""
    found: dict[tuple[str, str, str], tuple[str, str]] = {}
    discarded = 0
    for row in rows:
        fields = row.split("\t")
        if len(fields) != COLUMNS or fields[0] != "MX":
            discarded += 1
            continue
        postal_code, name, municipality, latitude, longitude = fields[1], fields[2].strip(), fields[5].strip(), fields[9], fields[10]
        if (not POSTAL_CODE.fullmatch(postal_code) or not valid_name(name, 150) or not valid_name(municipality, 100)
                or not COORDINATE.fullmatch(latitude) or not COORDINATE.fullmatch(longitude)
                or not (14 <= float(latitude) <= 33.5 and -119 <= float(longitude) <= -86)):
            discarded += 1
            continue
        found.setdefault((postal_code, name, municipality), (latitude, longitude))
    return [(*key, *value) for key, value in sorted(found.items())], discarded


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("zip")
    parser.add_argument("output")
    parser.add_argument("--fecha", required=True, help="fecha de descarga, AAAA-MM-DD")
    args = parser.parse_args()
    roots = (ROOT, Path(tempfile.gettempdir()))
    zip_path = ruta_segura(args.zip, roots)  # antes de leer nada: fuera de esas carpetas no se lee ni se escribe
    output_path = ruta_segura(args.output, roots)
    source = zip_path.read_bytes()
    with zipfile.ZipFile(zip_path) as archive:
        if archive.getinfo(MEMBER).file_size > MAX_MEMBER_BYTES:
            print("MX.txt es más grande de lo esperado.", file=sys.stderr)
            return 1
        text = archive.read(MEMBER).decode("utf-8")
    rows, discarded = convert(text.split("\n")[:-1] if text.endswith("\n") else text.split("\n"))
    header = [
        "# Códigos postales de México. Fuente: GeoNames (https://www.geonames.org), licencia CC BY 4.0.",
        f"# Descargado: {args.fecha} de https://download.geonames.org/export/zip/MX.zip (sha256 {hashlib.sha256(source).hexdigest()}).",
        "# Cambios sobre el original: solo cp, nombre, municipio, latitud y longitud; sin filas repetidas; ordenado.",
        "# cp\tnombre\tmunicipio\tlatitud\tlongitud",
    ]
    content = "\n".join(header + ["\t".join(row) for row in rows]) + "\n"
    with open(output_path, "wb") as raw, gzip.GzipFile(filename="", mode="wb", fileobj=raw, compresslevel=9, mtime=0) as target:
        target.write(content.encode("utf-8"))
    print(f"filas escritas: {len(rows)}; descartadas: {discarded}; bytes: {output_path.stat().st_size}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
