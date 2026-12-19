#!/usr/bin/env sh
set -eu
ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
python3 "$ROOT/scripts/validate-site.py"
DIST="$ROOT/dist"
rm -rf "$DIST"
mkdir -p "$DIST"
cp "$ROOT/index.html" "$ROOT/styles.css" "$ROOT/app.js" "$ROOT/404.html" "$DIST/"
cp -R "$ROOT/public/." "$DIST/"
if [ -d "$ROOT/downloads" ]; then mkdir -p "$DIST/downloads"; cp "$ROOT/downloads/BRQMouseStudio-Source.zip" "$DIST/downloads/"; fi
