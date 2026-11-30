#!/usr/bin/env bash
# Genera un ZIP con el código fuente del proyecto (sin .git ni artefactos de build).
set -euo pipefail

VERSION="${1:-1.0.0}"
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT_DIR="$ROOT/release"
ZIP="$OUT_DIR/book-finder-$VERSION.zip"

mkdir -p "$OUT_DIR"
rm -f "$ZIP"

(
  cd "$ROOT"
  zip -q -r "$ZIP" \
    bookfinder.py tests dotnet docs README.md LICENSE Makefile \
    .github/workflows/mirror.yml .gitlab-ci.yml scripts \
    -x '*/bin/*' '*/obj/*' '*/__pycache__/*' '*.pyc'
)

echo "$ZIP"
unzip -l "$ZIP" | tail -n 2
