#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")" && pwd)"
VERSION="1.0.0"
NAME="DarkwoodAICompanion-$VERSION"
DIST="$ROOT/dist"
STAGE="$DIST/$NAME"
DLL="$ROOT/DarkwoodAICompanion/bin/DarkwoodAICompanion.dll"

if [ ! -f "$DLL" ]; then
  echo "Missing $DLL - run build.sh first" >&2
  exit 1
fi

rm -rf "$STAGE"
mkdir -p "$STAGE/BepInEx/plugins/DarkwoodAICompanion"
cp "$DLL" "$STAGE/BepInEx/plugins/DarkwoodAICompanion/DarkwoodAICompanion.dll"
cp "$ROOT/README.md" "$STAGE/README.md"
cp "$ROOT/CHANGELOG.md" "$STAGE/CHANGELOG.md"
cp "$ROOT/LICENSE" "$STAGE/LICENSE"
mkdir -p "$STAGE/docs"
cp "$ROOT/docs/PERSONA_AND_BEHAVIOR.md" "$STAGE/docs/PERSONA_AND_BEHAVIOR.md"

ZIP="$DIST/$NAME.zip"
rm -f "$ZIP"
python - "$(cygpath -w "$STAGE")" "$(cygpath -w "$ZIP")" <<'EOF'
import os, sys, zipfile
stage, zip_path = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(zip_path, 'w', zipfile.ZIP_DEFLATED) as z:
    for base, dirs, files in os.walk(stage):
        dirs.sort()
        for f in sorted(files):
            full = os.path.join(base, f)
            rel = os.path.relpath(full, stage).replace('\\', '/')
            z.write(full, rel)
EOF
echo "Packaged: $ZIP"
python - "$(cygpath -w "$ZIP")" <<'EOF'
import sys, zipfile
with zipfile.ZipFile(sys.argv[1]) as z:
    for i in z.infolist():
        print(i.filename + '  ' + str(i.file_size))
EOF
