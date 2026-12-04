#!/usr/bin/env python3
"""Genera las cifras de evidencia del backend (docs/evaluacion/generado/cifras.json y cifras.md).

Solo lectura del repositorio. Sin red por omisión. Opciones:
  --gh      consulta el estado de GitHub con `gh` (protección de ramas, rulesets, seguridad, ejecuciones de ci-deploy)
  --sonar   lee el estado del quality gate de SonarCloud por la API pública (sin token)
Cada cifra lleva su método: «estático» (se cuenta en archivos del repositorio, NO es una corrida de pruebas) o «consulta».
Uso: python docs/evaluacion/generar_evidencia.py [--gh] [--sonar] [--sonar-project Tensei-Devs_knock-backend]
"""
from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(__file__).resolve().parent / "generado"
METHODS = {"get", "put", "post", "delete", "patch", "head", "options"}


def run(*args: str) -> str:
    result = subprocess.run(args, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
    return result.stdout.strip() if result.returncode == 0 else ""


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8", errors="replace")


def endpoints() -> dict:
    result: dict = {"metodo": "estático: operaciones de los openapi*.json (ruta × método)", "por_contrato": {}}
    total = 0
    for spec in sorted((ROOT / "docs").glob("openapi*.json")):
        paths = json.loads(read(spec)).get("paths", {})
        count = sum(1 for item in paths.values() for method in item if method.lower() in METHODS)
        result["por_contrato"][spec.name] = count
        total += count
    result["total"] = total
    return result


def tests() -> dict:
    """Recuento ESTÁTICO de [Fact]/[Theory] por proyecto de pruebas. Una Theory con varios datos cuenta una vez: no es el número de casos de una corrida."""
    result: dict = {"metodo": "estático: atributos [Fact] y [Theory] en tests/<Tipo> (NO es una corrida; una Theory cuenta una vez)", "por_tipo": {}}
    for kind in ("UnitTest", "IntegrationTest", "SecurityTest", "DatabaseTest", "ArchitectureTest", "ContractTest", "PerformanceTest"):
        folder = ROOT / "tests" / kind
        facts = theories = 0
        if folder.is_dir():
            for file in folder.rglob("*.cs"):
                if "obj" in file.parts or "bin" in file.parts:
                    continue
                text = read(file)
                facts += len(re.findall(r"\[Fact(?:\(|\])", text))
                theories += len(re.findall(r"\[Theory(?:\(|\])", text))
        result["por_tipo"][kind] = {"facts": facts, "theories": theories}
    return result


def agentes_y_skills() -> dict:
    def count_files(folder: str, pattern: str) -> int:
        path = ROOT / folder
        return len(list(path.glob(pattern))) if path.is_dir() else 0

    def count_dirs(folder: str) -> int:
        path = ROOT / folder
        return len([p for p in path.iterdir() if p.is_dir()]) if path.is_dir() else 0

    return {
        "metodo": "estático: archivos por carpeta. La canónica es .agents/ (las demás son reflejos); hay que fijar y documentar cuál cuenta",
        "agentes": {
            ".agents/agents": count_files(".agents/agents", "*.md"),
            ".claude/agents": count_files(".claude/agents", "*.md"),
            ".github/agents": count_files(".github/agents", "*.agent.md"),
            ".opencode/agents": count_files(".opencode/agents", "*.md"),
        },
        "skills": {
            ".agents/skills": count_dirs(".agents/skills"),
            ".claude/skills": count_dirs(".claude/skills"),
            ".opencode/skills": count_dirs(".opencode/skills"),
        },
    }


def memoria() -> dict:
    historial = ROOT / "Memoria.md"
    entradas = [p for p in (ROOT / "docs" / "memoria").glob("*.md") if p.name not in ("README.md", "INDEX.md")] if (ROOT / "docs" / "memoria").is_dir() else []
    text = read(historial) if historial.exists() else ""
    return {
        "metodo": "estático: Memoria.md (historial hasta 2026-11-20) y docs/memoria/ (un archivo por PR desde 2026-11-21)",
        "memoria_md_lineas": len(text.splitlines()),
        "memoria_md_secciones": len(re.findall(r"^## ", text, re.M)),
        "entradas_por_tarea": len(entradas),
    }


def specs() -> dict:
    folders = [p for p in (ROOT / "specs").iterdir() if p.is_dir()] if (ROOT / "specs").is_dir() else []
    states: dict[str, int] = {}
    for folder in folders:
        task = folder / "task.md"
        if not task.exists():
            continue
        for line in read(task).splitlines():
            if re.match(r"\| T-\d+ ", line):
                cells = [c.strip() for c in line.strip().strip("|").split("|")]
                state = cells[-1].lower()
                key = "hecha" if state.startswith("hecha") else "parcial" if state.startswith(("parcial", "en revisión", "en revision")) else "pendiente" if state.startswith("pendiente") else "otro"
                states[key] = states.get(key, 0) + 1
    return {"metodo": "estático: filas de tabla de specs/*/task.md por la palabra con que empieza el estado (task.md puede estar desactualizado)", "specs": len(folders), "tareas_por_estado": states}


def replicas() -> dict:
    result: dict = {"metodo": "estático: bloque replicas de deploy/apps/envs/*.tfvars (NO es el estado desplegado; para eso, az containerapp replica list)", "entornos": {}}
    for tfvars in sorted((ROOT / "deploy" / "apps" / "envs").glob("*.tfvars")):
        text = read(tfvars)
        result["entornos"][tfvars.stem] = {name: {"min": int(a), "max": int(b)} for name, a, b in re.findall(r"(\w+)\s*=\s*\{\s*min\s*=\s*(\d+)\s*,\s*max\s*=\s*(\d+)\s*\}", text)}
    return result


def github() -> dict:
    result: dict = {"metodo": "consulta: gh api (solo lectura)"}
    repo = run("gh", "repo", "view", "--json", "nameWithOwner", "--jq", ".nameWithOwner")
    if not repo:
        return {**result, "disponible": False}
    result["repositorio"] = repo
    result["rama_predeterminada"] = run("gh", "repo", "view", "--json", "defaultBranchRef", "--jq", ".defaultBranchRef.name")
    result["rulesets"] = run("gh", "api", f"repos/{repo}/rulesets", "--jq", "length")
    result["seguridad"] = run("gh", "api", f"repos/{repo}", "--jq", ".security_and_analysis | with_entries(.value |= .status)")
    result["ci_deploy_ultimas"] = run("gh", "run", "list", "--workflow", "ci-deploy", "--limit", "5", "--json", "conclusion,createdAt", "--jq", "[.[]|{conclusion,createdAt}]")
    return result


def sonar(project: str) -> dict:
    """Estado del quality gate por la API pública de SonarCloud (no pide token en proyectos públicos).
    `quality_gate_manual` queda vacío para que lo capture una persona si la API no responde."""
    result: dict = {"metodo": "consulta: https://sonarcloud.io/api/qualitygates/project_status (rama principal)", "proyecto": project, "quality_gate_manual": ""}
    url = f"https://sonarcloud.io/api/qualitygates/project_status?projectKey={project}"
    try:
        with urllib.request.urlopen(url, timeout=15) as response:  # noqa: S310 (URL fija de SonarCloud)
            data = json.load(response)
        status = data.get("projectStatus", {})
        result["quality_gate"] = status.get("status", "DESCONOCIDO")
        result["condiciones"] = [{"metrica": c.get("metricKey"), "estado": c.get("status")} for c in status.get("conditions", [])]
        result["nota"] = "NONE = todavía no hay análisis" if result["quality_gate"] == "NONE" else ""
    except (urllib.error.URLError, TimeoutError, json.JSONDecodeError) as exc:
        result["quality_gate"] = "NO DISPONIBLE"
        result["error"] = type(exc).__name__
        result["nota"] = "No se pudo leer la API pública: captura el estado a mano en quality_gate_manual"
    return result


def markdown(data: dict) -> str:
    lines = [f"# Cifras de evidencia del backend", "", f"Generado el {data['fecha']} sobre el commit `{data['sha']}` (rama `{data['rama']}`). **No edites este archivo a mano:** corre `python docs/evaluacion/generar_evidencia.py`.", ""]
    ep = data["endpoints"]
    lines += ["## Endpoints", f"_{ep['metodo']}_", "", "| Contrato | Operaciones |", "|---|---|"]
    lines += [f"| `{name}` | {n} |" for name, n in ep["por_contrato"].items()]
    lines += [f"| **Total** | **{ep['total']}** |", ""]
    t = data["pruebas"]
    lines += ["## Pruebas (recuento estático)", f"_{t['metodo']}_", "", "| Tipo | `[Fact]` | `[Theory]` |", "|---|---|---|"]
    lines += [f"| {k} | {v['facts']} | {v['theories']} |" for k, v in t["por_tipo"].items()]
    lines += ["", "Las cifras de una corrida real (casos ejecutados, cobertura) salen del artefacto `api-reports` y del log del job «API — build, formato y pruebas» de `ci-pr`; no se mezclan con este recuento.", ""]
    a = data["agentes_y_skills"]
    lines += ["## Agentes y skills", f"_{a['metodo']}_", "", "| Carpeta | Cantidad |", "|---|---|"]
    lines += [f"| agentes · `{k}` | {v} |" for k, v in a["agentes"].items()] + [f"| skills · `{k}` | {v} |" for k, v in a["skills"].items()]
    m = data["memoria"]
    lines += ["", "## Memoria", f"_{m['metodo']}_", "", f"- `Memoria.md`: {m['memoria_md_lineas']} líneas y {m['memoria_md_secciones']} secciones.", f"- `docs/memoria/`: {m['entradas_por_tarea']} entradas por tarea.", ""]
    s = data["specs"]
    lines += ["## Specs", f"_{s['metodo']}_", "", f"- Specs: {s['specs']}.", "- Tareas por estado: " + ", ".join(f"{k} {v}" for k, v in sorted(s["tareas_por_estado"].items())), ""]
    r = data["replicas"]
    lines += ["## Réplicas por entorno", f"_{r['metodo']}_", ""]
    for env, services in r["entornos"].items():
        lines.append(f"- `{env}`: " + ", ".join(f"{n} {v['min']}-{v['max']}" for n, v in services.items()))
    if "github" in data:
        g = data["github"]
        lines += ["", "## GitHub", f"_{g['metodo']}_", "", f"```\n{json.dumps({k: v for k, v in g.items() if k != 'metodo'}, ensure_ascii=False, indent=2)}\n```"]
    if "sonarcloud" in data:
        q = data["sonarcloud"]
        lines += ["", "## SonarCloud", f"_{q['metodo']}_", "", f"- Proyecto: `{q['proyecto']}`", f"- **Quality gate: {q.get('quality_gate')}**" + (f" ({q['nota']})" if q.get("nota") else ""), f"- Captura manual (si la API no responde): {q['quality_gate_manual'] or '_vacío_'}"]
    lines.append("")
    return "\n".join(lines)


def sources(folder: str) -> dict[str, str]:
    base = ROOT / folder
    return {p.relative_to(ROOT).as_posix(): read(p) for p in base.rglob("*.cs") if "obj" not in p.parts and "bin" not in p.parts} if base.is_dir() else {}


def literals(text: str) -> list[str]:
    """Cadenas del archivo, con las constantes propias sustituidas en las interpoladas (las rutas suelen armarse por partes)."""
    constants = dict(re.findall(r'(?:const|static readonly)\s+string\s+(\w+)\s*=\s*"([^"\n]*)"', text))
    found = []
    for value in re.findall(r'"((?:[^"\\\n]|\\.)*)"', text):
        for _ in range(3):
            value = re.sub(r"\{(\w+)\}", lambda m: constants.get(m.group(1), m.group(0)), value)
        found.append(value)
    return found


def route_pattern(path: str) -> re.Pattern[str]:
    parts = []
    for part in path.replace("/api/v{version}", "/api/v1").strip("/").split("/"):
        parts.append(r"(?:\{[^/]*\}|<[^/]*>|:\w+|[^/?\s`|]+)" if part.startswith("{") else re.escape(part))
    return re.compile("/" + "/".join(parts) + r"(?![\w/-])")


def controller_types(code: str) -> set[str]:
    names = set(re.findall(r"class\s+(\w+Controller)\b", code))
    for params in re.findall(r"class\s+\w+Controller\s*\(([^)]*)\)", code, re.S):
        names.update(re.findall(r"\b(I?[A-Z]\w+(?:Service|Store|Cache|Policy|Reader|Query|Handler))\b", params))
    return names


def endpoint_inventory() -> list[dict]:
    """Una fila por operación de los contratos por servicio. Es una HEURÍSTICA de citas, no una medida de cobertura."""
    suites = {kind: {path: "\n".join(literals(text)) for path, text in sources(f"tests/{kind}").items()} for kind in ("IntegrationTest", "SecurityTest", "ContractTest")}
    unit = sources("tests/UnitTest")
    controllers = {Path(path).stem: text for path, text in sources("src").items() if path.endswith("Controller.cs")}
    specs_text = {p.parent.name: read(p) for p in sorted((ROOT / "specs").glob("*/spec.md"))}
    rows = []
    for file, service in (("openapi.identity.v1.json", "identity"), ("openapi.messaging.v1.json", "messaging"), ("openapi.v1.json", "market")):
        for path, item in sorted(json.loads(read(ROOT / "docs" / file)).get("paths", {}).items()):
            for method, operation in item.items():
                if method.lower() not in METHODS or path == "/health":
                    continue
                pattern = route_pattern(path)
                short = re.compile(route_pattern(path).pattern.replace("/api/v1", "(?<![\w-])", 1)) if path.startswith("/api/v{version}/") else pattern
                tag = (operation.get("tags") or [""])[0]
                types = controller_types(controllers.get(f"{tag}Controller", ""))
                row = {
                    "servicio": service, "metodo": method.upper(), "ruta": path.replace("{version}", "1"),
                    "tipo": "interna" if "/interno/" in path else "panel" if "/admin/" in path or "/panel/" in path else "app o pública",
                    "controlador": f"{tag}Controller",
                    "specs": sorted({name.split("-")[0] for name, text in specs_text.items() if pattern.search(text.replace("/api/v{version}", "/api/v1")) or short.search(text)}),
                    "unitarias": sorted(Path(p).stem for p, text in unit.items() if any(re.search(rf"\b{t}\b", text) for t in types)),
                }
                for kind, files in suites.items():
                    row[kind] = sorted(Path(p).stem for p, text in files.items() if pattern.search(text))
                rows.append(row)
    return rows


def inventory_markdown(data: dict, rows: list[dict]) -> str:
    def cell(names: list[str]) -> str:
        return "—" if not names else f"{names[0]} (+{len(names) - 1})" if len(names) > 1 else names[0]

    lines = [
        "# Inventario de endpoints y sus pruebas", "",
        f"Generado el {data['fecha']} sobre `{data['sha']}`. **No lo edites:** `python docs/evaluacion/generar_evidencia.py`.", "",
        "Fuente: `docs/openapi.*.v1.json` (sin `/health`; el hub `/hubs/chat` y las rutas del gateway no están en los contratos).", "",
        "Es una **heurística de citas**: «integración», «seguridad» y «contrato» son archivos de prueba que contienen la ruta (sin distinguir el método HTTP); "
        "«unitarias», archivos que nombran el controlador o un servicio de su constructor. «—» significa que no se encontró cita, no que la función no funcione. "
        "Un número `(+N)` indica más archivos: están en `cifras.json`.", "",
        "## Resumen", "", "| Grupo | Operaciones | Sin spec | Sin unitarias | Sin integración | Sin seguridad |", "|---|---|---|---|---|---|",
    ]
    for kind in ("app o pública", "panel", "interna"):
        group = [r for r in rows if r["tipo"] == kind]
        lines.append(f"| {kind} | {len(group)} | " + " | ".join(str(sum(1 for r in group if not r[k])) for k in ("specs", "unitarias", "IntegrationTest", "SecurityTest")) + " |")
    lines += ["", "## Detalle", "", "| Servicio | Operación | Tipo | Spec | Unitarias | Integración | Seguridad | Contrato |", "|---|---|---|---|---|---|---|---|"]
    for r in rows:
        lines.append(f"| {r['servicio']} | `{r['metodo']} {r['ruta']}` | {r['tipo']} | {', '.join(r['specs']) or '—'} | " + " | ".join(cell(r[k]) for k in ("unitarias", "IntegrationTest", "SecurityTest", "ContractTest")) + " |")
    return "\n".join(lines) + "\n"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--gh", action="store_true")
    parser.add_argument("--sonar", action="store_true")
    parser.add_argument("--sonar-project", default="Tensei-Devs_knock-backend")
    args = parser.parse_args()
    data = {
        "fecha": datetime.now(timezone.utc).strftime("%Y-%m-%d"),
        "sha": run("git", "rev-parse", "--short", "HEAD") or "desconocido",
        "rama": run("git", "rev-parse", "--abbrev-ref", "HEAD") or "desconocida",
        "endpoints": endpoints(),
        "pruebas": tests(),
        "agentes_y_skills": agentes_y_skills(),
        "memoria": memoria(),
        "specs": specs(),
        "replicas": replicas(),
    }
    if args.gh:
        data["github"] = github()
    if args.sonar:
        data["sonarcloud"] = sonar(args.sonar_project)
    rows = endpoint_inventory()
    data["inventario_endpoints"] = rows
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "endpoints.md").write_text(inventory_markdown(data, rows), encoding="utf-8", newline="\n")
    (OUT / "cifras.json").write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    (OUT / "cifras.md").write_text(markdown(data), encoding="utf-8", newline="\n")
    print(f"Escrito {OUT.relative_to(ROOT)}/cifras.json y cifras.md ({data['endpoints']['total']} operaciones)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
