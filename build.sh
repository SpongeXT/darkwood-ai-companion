#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")" && pwd)"
DOTNET="${DOTNET:-}"
if [ -z "$DOTNET" ]; then
  if command -v dotnet >/dev/null 2>&1; then DOTNET="$(command -v dotnet)"; else DOTNET="$HOME/.dotnet/dotnet.exe"; fi
fi
CSC="${CSC:-}"
if [ -z "$CSC" ]; then
  for root in "$(dirname "$DOTNET")" "${DOTNET_ROOT:-}" "$HOME/.dotnet" "/c/Program Files/dotnet"; do
    [ -n "$root" ] || continue
    hit="$(ls -d "$root"/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | sort -V | tail -n 1 || true)"
    if [ -n "$hit" ]; then CSC="$hit"; break; fi
  done
fi
if [ -n "$CSC" ]; then CSC="$(cygpath -m "$CSC")"; fi
FW="${FRAMEWORK_DIR:-$(cygpath -m "${WINDIR:-C:/Windows}")/Microsoft.NET/Framework64/v4.0.30319}"
GAME="${GAME_DIR:-F:/SteamLibrary/steamapps/common/Darkwood}"
MANAGED="$GAME/Darkwood_Data/Managed"
CORE="$GAME/BepInEx/core"
OUT="$ROOT/DarkwoodAICompanion/bin"
DEPLOY="$GAME/BepInEx/plugins/DarkwoodAICompanion"

if [ ! -f "$CSC" ]; then
  echo "Roslyn csc.dll not found (looked next to $DOTNET). Set CSC=/path/to/csc.dll or install the .NET SDK." >&2
  exit 1
fi
if [ ! -f "$CORE/BepInEx.dll" ] || [ ! -f "$MANAGED/Assembly-CSharp.dll" ]; then
  echo "Game assemblies not found under $GAME. Set GAME_DIR=/path/to/Darkwood." >&2
  exit 1
fi

mkdir -p "$OUT" "$DEPLOY"

cd "$ROOT"
mapfile -t SOURCES < <(find DarkwoodAICompanion -name '*.cs' -not -path '*/obj/*' -not -path '*/bin/*' | sort)

"$DOTNET" "$CSC" -nologo -noconfig -nostdlib+ -target:library -langversion:9.0 -optimize+ \
  -out:"$(cygpath -w "$OUT/DarkwoodAICompanion.dll")" \
  -r:"$FW/mscorlib.dll" \
  -r:"$FW/System.dll" \
  -r:"$FW/System.Core.dll" \
  -r:"$FW/System.Net.Http.dll" \
  -r:"$FW/System.Xml.dll" \
  -r:"$CORE/BepInEx.dll" \
  -r:"$CORE/0Harmony.dll" \
  -r:"$MANAGED/Assembly-CSharp.dll" \
  -r:"$MANAGED/UnityEngine.dll" \
  -r:"$MANAGED/UnityEngine.CoreModule.dll" \
  -r:"$MANAGED/UnityEngine.IMGUIModule.dll" \
  -r:"$MANAGED/UnityEngine.InputLegacyModule.dll" \
  -r:"$MANAGED/UnityEngine.PhysicsModule.dll" \
  -r:"$MANAGED/UnityEngine.AudioModule.dll" \
  -r:"$MANAGED/UnityEngine.TextRenderingModule.dll" \
  -r:"$MANAGED/UnityEngine.UnityWebRequestModule.dll" \
  -r:"$MANAGED/UnityEngine.UIModule.dll" \
  -r:"$MANAGED/UnityEngine.UI.dll" \
  -r:"$MANAGED/UnityEngine.ScreenCaptureModule.dll" \
  -r:"$MANAGED/UnityEngine.ImageConversionModule.dll" \
  -r:"$MANAGED/Newtonsoft.Json.dll" \
  -r:"$MANAGED/netstandard.dll" \
  "${SOURCES[@]}"

if cp "$OUT/DarkwoodAICompanion.dll" "$DEPLOY/DarkwoodAICompanion.dll" 2>/dev/null; then
  echo "Built and deployed: $DEPLOY/DarkwoodAICompanion.dll"
else
  echo "Built: $OUT/DarkwoodAICompanion.dll (deploy skipped: $DEPLOY/DarkwoodAICompanion.dll is locked — close the game and copy it manually)"
fi
