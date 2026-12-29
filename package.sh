#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")" && pwd)"
VERSION="1.0.0"
NAME="DarkwoodAICompanion-$VERSION"
DIST="$ROOT/dist"
STAGE="$DIST/$NAME"
DLL="$ROOT/DarkwoodAICompanion/bin/DarkwoodAICompanion.dll"
BEPINEX_VERSION="5.4.23.6"
BEPINEX_ZIP="$ROOT/tools/BepInEx_win_x64_$BEPINEX_VERSION.zip"
BEPINEX_URL="https://github.com/BepInEx/BepInEx/releases/download/v$BEPINEX_VERSION/BepInEx_win_x64_$BEPINEX_VERSION.zip"

if [ ! -f "$DLL" ]; then
  echo "Missing $DLL - run build.sh first" >&2
  exit 1
fi

if [ ! -f "$BEPINEX_ZIP" ]; then
  mkdir -p "$ROOT/tools"
  echo "Downloading BepInEx $BEPINEX_VERSION..."
  curl -fsSL -o "$BEPINEX_ZIP" "$BEPINEX_URL"
fi

rm -rf "$STAGE"
mkdir -p "$STAGE/BepInEx/plugins/DarkwoodAICompanion"
unzip -q -o "$BEPINEX_ZIP" -d "$STAGE"
cp "$DLL" "$STAGE/BepInEx/plugins/DarkwoodAICompanion/DarkwoodAICompanion.dll"
cp "$ROOT/README.md" "$STAGE/README.md"
cp "$ROOT/README_EN.md" "$STAGE/README_EN.md"
cp "$ROOT/CHANGELOG.md" "$STAGE/CHANGELOG.md"
cp "$ROOT/LICENSE" "$STAGE/LICENSE"
cp "$ROOT/THIRD_PARTY_NOTICES.md" "$STAGE/THIRD_PARTY_NOTICES.md"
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
