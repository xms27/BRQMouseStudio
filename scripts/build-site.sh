#!/usr/bin/env sh
set -eu
ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
test -s "$ROOT/index.html"
test -s "$ROOT/styles.css"
test -s "$ROOT/app.js"
grep -Fq 'Screen Monitor / OCR' "$ROOT/index.html"
grep -Fq 'Smart Macros' "$ROOT/index.html"
grep -Eiq 'not a screenshot|ليس لقطة شاشة' "$ROOT/index.html"
DIST="$ROOT/dist"
rm -rf "$DIST"
mkdir -p "$DIST"
cp "$ROOT/index.html" "$ROOT/styles.css" "$ROOT/app.js" "$ROOT/404.html" "$DIST/"
cp -R "$ROOT/public/." "$DIST/"
if [ -d "$ROOT/downloads" ]; then mkdir -p "$DIST/downloads"; cp "$ROOT/downloads/BRQMouseStudio-Source.zip" "$DIST/downloads/"; fi
