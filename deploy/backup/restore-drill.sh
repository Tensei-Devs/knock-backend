#!/usr/bin/env bash
# Simulacro de restauración AISLADO (spec 003, R-08 · control 41 de la matriz de seguridad).
#
# Restaura un archivo de respaldo (el que genera `mongo-backup.sh dump`) en un contenedor MongoDB TEMPORAL y local,
# y comprueba colecciones, conteos de documentos e índices. No se conecta a ninguna base remota, no lee ni escribe
# nada en Azure y no usa cadenas de conexión: el contenedor no publica puertos y se elimina al terminar.
#
# Uso:
#   restore-drill.sh <archivo.gz> <base_de_origen> [manifiesto.json]
#
#   archivo.gz       salida de `mongo-backup.sh dump` (mongodump --archive --gzip). Solo se lee.
#   base_de_origen   nombre de la base que contiene el archivo (la de KNOCK_BACKUP_SOURCE_DB).
#   manifiesto.json  opcional, {"coleccion": {"documentos": N, "indices": M}}. Si se da, el simulacro falla si algo no coincide.
#
# Variables opcionales: KNOCK_DRILL_IMAGE (imagen de MongoDB; por defecto la misma fijada por digest en las pruebas).
# Requiere Docker. Imprime la tabla de verificación (sin datos de los documentos) y termina con 0 solo si todo coincide.
set -euo pipefail

usage() { echo "Uso: $0 <archivo.gz> <base_de_origen> [manifiesto.json]" >&2; exit 2; }
[[ $# -ge 2 && $# -le 3 ]] || usage
archive="$1"; source_db="$2"; manifest="${3:-}"

[[ -f "$archive" ]] || { echo "No existe el archivo de respaldo." >&2; exit 2; }
[[ -z "$manifest" || -f "$manifest" ]] || { echo "No existe el manifiesto." >&2; exit 2; }
[[ "$source_db" =~ ^[A-Za-z0-9_-]{1,63}$ ]] || { echo "Nombre de base no válido (letras, dígitos, '_' o '-')." >&2; exit 2; }
command -v docker >/dev/null || { echo "Se necesita Docker para el simulacro aislado." >&2; exit 2; }

image="${KNOCK_DRILL_IMAGE:-mongo:8.0@sha256:b9924c330a8bbc5800fe9c69f04a84e221eca7b28fd049a0354147d9908fa142}"
suffix="$(od -An -N6 -tx1 /dev/urandom | tr -d ' \n')"
name="knock-restore-drill-$suffix"
target_db="drill_$suffix"
export MSYS_NO_PATHCONV=1 PYTHONIOENCODING=utf-8

# Git Bash en Windows: Docker necesita la ruta de Windows.
if command -v cygpath >/dev/null; then archive="$(cygpath -m "$archive")"; fi

cleanup() { docker rm -f "$name" >/dev/null 2>&1 || true; }
trap cleanup EXIT

# Sin `-p`: el contenedor no es alcanzable desde la red; se usa solo con `docker exec`.
docker run -d --rm --name "$name" --network none --read-only --user 999:999 -v "$archive:/respaldo.archive.gz:ro" \
  --tmpfs /tmp:uid=999,gid=999 --tmpfs /data/db:uid=999,gid=999 --tmpfs /data/configdb:uid=999,gid=999 \
  --security-opt no-new-privileges --cap-drop ALL "$image" mongod --bind_ip 127.0.0.1 >/dev/null

for _ in $(seq 1 60); do
  docker exec "$name" mongosh --quiet --eval 'db.runCommand({ping:1}).ok' >/dev/null 2>&1 && break
  sleep 1
done
docker exec "$name" mongosh --quiet --eval 'db.runCommand({ping:1}).ok' >/dev/null 2>&1 \
  || { echo "El contenedor temporal no arrancó." >&2; exit 1; }

log="$(mktemp)"
status=0
docker exec "$name" mongorestore --archive=/respaldo.archive.gz --gzip   --nsInclude="$source_db.*" --nsFrom="$source_db.*" --nsTo="$target_db.*"   --numParallelCollections=1 --numInsertionWorkersPerCollection=1 >"$log" 2>&1 || status=$?
tail -n 3 "$log"
if (( status != 0 )) || grep -Eq "Failed:|[1-9][0-9]* document\(s\) failed to restore" "$log"; then
  rm -f "$log"; echo "La restauración reportó errores (código $status)." >&2; exit 1
fi
rm -f "$log"

# Conteos e índices por colección, en JSON (solo nombres y números).
result="$(docker exec "$name" mongosh --quiet "$target_db" --eval '
  const out = {};
  db.getCollectionNames().forEach(n => { out[n] = { documentos: db.getCollection(n).countDocuments({}), indices: db.getCollection(n).getIndexes().length }; });
  print(JSON.stringify(out));')"

python3 - "$result" "$manifest" <<'PY'
import json, sys
actual = json.loads(sys.argv[1])
if not actual:
    print("FALLA: la base restaurada no tiene colecciones."); sys.exit(1)
expected = json.load(open(sys.argv[2], encoding="utf-8")) if sys.argv[2] else None
bad = []
print(f"{'colección':<40}{'documentos':>12}{'índices':>9}  estado")
for name in sorted(set(actual) | set(expected or {})):
    a = actual.get(name); e = (expected or {}).get(name)
    ok = a is not None and (e is None or (a["documentos"], a["indices"]) == (e["documentos"], e["indices"]))
    if expected is not None and not ok: bad.append(name)
    print(f"{name:<40}{(a or {}).get('documentos', '-'):>12}{(a or {}).get('indices', '-'):>9}  {'OK' if ok else 'NO COINCIDE'}")
print("Sin manifiesto: solo se comprobó que la restauración termina y que las colecciones tienen datos." if expected is None else ("Todo coincide con el manifiesto." if not bad else f"FALLA: {len(bad)} colección(es) no coinciden."))
sys.exit(1 if bad else 0)
PY
