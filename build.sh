#!/usr/bin/env bash
# Builds the single-file release: DamiCafe.exe (Windows) or DamiCafe (Linux) with the web files embedded.
# Usage: ./build.sh [version] [runtime]     e.g. ./build.sh 1.0.1 win-x64
set -euo pipefail
VERSION="${1:-1.0.0}"
RID="${2:-win-x64}"
OUT="out/$RID"
rm -rf "out/stage-$RID" "$OUT"

# step 1: normal publish, only to collect every web file (including Blazor's own scripts)
dotnet publish -c Release -r "$RID" --self-contained -p:Version="$VERSION" -o "out/stage-$RID"

# step 2: single-file publish with those web files embedded in the program
dotnet publish -c Release -r "$RID" --self-contained \
  -p:Version="$VERSION" -p:EmbedWeb="$(pwd)/out/stage-$RID/wwwroot" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none \
  -o "$OUT"

# the program no longer needs the loose web files
rm -rf "$OUT/wwwroot" "$OUT"/*.staticwebassets.endpoints.json "$OUT/web.config" "out/stage-$RID"
ls -la "$OUT"
