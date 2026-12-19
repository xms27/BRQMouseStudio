#!/usr/bin/env python3
"""Create the root-layout source bundle consumed by .github/workflows/build.yml."""
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

ROOT = Path(__file__).resolve().parents[1]
ARCHIVE = ROOT / "BRQMouseStudio-Source.zip"
FILES = [
    "404.html", "README.md", "architecture.md", "app.config.ts", "app.js",
    "index.html", "requirements.md", "styles.css",
]
DIRS = ["docs", "installer", "public", "scripts", "src"]
EXCLUDED_DIRS = {"__pycache__", "bin", "obj", "node_modules", "dist"}
paths = {ROOT / name for name in FILES if (ROOT / name).is_file()}
for dirname in DIRS:
    base = ROOT / dirname
    if not base.exists():
        continue
    for path in base.rglob("*"):
        if not path.is_file() or path.is_symlink():
            continue
        relative_parts = path.relative_to(ROOT).parts
        if any(part in EXCLUDED_DIRS for part in relative_parts):
            continue
        paths.add(path)

if not paths:
    raise SystemExit("No source files found")
with ZipFile(ARCHIVE, "w", compression=ZIP_DEFLATED, compresslevel=9) as bundle:
    for path in sorted(paths):
        bundle.write(path, path.relative_to(ROOT).as_posix())
with ZipFile(ARCHIVE) as bundle:
    corrupt = bundle.testzip()
    required = {"src/BRQMouseStudio/BRQMouseStudio.csproj", "installer/BRQMouseStudio.iss", "src/BRQMouseStudio/MainForm.cs"}
    missing = required.difference(bundle.namelist())
    if corrupt or missing:
        raise SystemExit(f"Invalid source bundle: corrupt={corrupt}, missing={sorted(missing)}")
print(f"Created {ARCHIVE.name} with {len(paths)} files ({ARCHIVE.stat().st_size:,} bytes)")
