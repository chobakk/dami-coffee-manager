#!/usr/bin/env bash
# Builds the single-file release with the web files embedded.
#   win-x64   → out/win-x64/DamiCafe.exe   (Windows desktop app: own window, also serves tablets/phones)
#   linux-x64 → out/linux-x64/DamiCafe-linux-x64 (server only, opens in a browser)
# Usage: ./build.sh [version] [runtime]
set -euo pipefail
VERSION="${1:-1.2.4}"
RID="${2:-win-x64}"
OUT="out/$RID"
if [[ "$RID" == win-* ]]; then PROJ=Desktop/DamiCafe.Desktop.csproj; else PROJ=CafeDami.csproj; fi
rm -rf "out/stage-$RID" "$OUT"

# step 1: normal publish, only to collect every web file (including Blazor's own scripts)
dotnet publish "$PROJ" -c Release -r "$RID" --self-contained -p:Version="$VERSION" -o "out/stage-$RID"

# step 2: single-file publish with those web files embedded in the program
dotnet publish "$PROJ" -c Release -r "$RID" --self-contained \
  -p:Version="$VERSION" -p:EmbedWeb="$(pwd)/out/stage-$RID/wwwroot" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=false \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none \
  -o "$OUT"

# the program no longer needs the loose web files
rm -rf "$OUT/wwwroot" "$OUT"/*.staticwebassets.endpoints.json "$OUT/web.config" "$OUT"/*.pdb "$OUT"/*.xml "$OUT/CafeDami.runtimeconfig.json" "out/stage-$RID"
[[ "$RID" == linux-* ]] && mv "$OUT/CafeDami" "$OUT/DamiCafe-linux-x64"
ls -la "$OUT"
