#!/usr/bin/env bash
# Windows 7 edition → out/win7-x64/DamiCafe-win7.exe (.NET 6 + WPF/WebView2; same screens and database as the main app).
# Usage: ./build-win7.sh [version]
set -euo pipefail
VERSION="${1:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)}"
SRC=out/win7-src; OUT=out/win7-x64
rm -rf "$SRC" "$OUT" out/stage-win7
mkdir -p "$SRC"
cp -r Components Data Services wwwroot dami.ico Directory.Build.props "$SRC/"
cp Desktop/*.cs "$SRC/"
rm -f "$SRC/Components/App.razor" "$SRC/Components/Pages/Error.razor" "$SRC"/Components/Layout/ReconnectModal.razor*
cp -r Win7/. "$SRC/"
# Windows 7 has an older browser engine (Chromium 109): turn modern colours (oklch, color-mix…) into plain ones
npx --yes lightningcss-cli@1 --minify --targets "chrome >= 109" "$SRC/wwwroot/app.css" -o "$SRC/wwwroot/app.css"
P="$SRC/DamiCafe.Win7.csproj"
dotnet publish "$P" -c Release -r win-x64 --self-contained -p:Version="$VERSION" -o out/stage-win7
dotnet publish "$P" -c Release -r win-x64 --self-contained -p:Version="$VERSION" -p:EmbedWeb="$(pwd)/out/stage-win7/wwwroot" \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "$OUT"
rm -rf "$OUT/wwwroot" "$OUT"/*.pdb "$OUT"/*.xml "$OUT/web.config" out/stage-win7
mv "$OUT/DamiCafe.exe" "$OUT/DamiCafe-win7.exe"
ls -la "$OUT"
