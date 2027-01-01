#!/usr/bin/env bash
# End-to-end test of the background update on Linux, against a local stand-in for GitHub.
# Usage: ./update-test.sh   (builds versions 1.0.0 and 9.9.9; needs the .NET SDK, python3 and curl)
set -euo pipefail
export CI=true   # keeps the test runs out of the developer's device list
cd "$(dirname "$0")"
T=$(mktemp -d); N=DamiCafe-linux-x64; PORT=5871; API=5872
stop() { pkill -f "^(\./|$T/app/)$N" || true; sleep 2; }
cleanup() { stop; kill "${SERVER:-}" 2>/dev/null || true; rm -rf "$T"; }
trap cleanup EXIT
mkdir -p "$T/app" "$T/web/repos/chobakk/dami-coffee-manager/releases"
./build.sh 1.0.0 linux-x64 > "$T/build.log" || { cat "$T/build.log"; exit 1; }; cp out/linux-x64/$N "$T/old"
./build.sh 9.9.9 linux-x64 > "$T/build.log" || { cat "$T/build.log"; exit 1; }; cp out/linux-x64/$N "$T/web/$N"
release() { # version digest
  cat > "$T/web/repos/chobakk/dami-coffee-manager/releases/latest" <<J
{"tag_name":"v$1","body":"","html_url":"","assets":[{"name":"$N","url":"","browser_download_url":"http://127.0.0.1:$API/$N","size":$(stat -c %s "$T/web/$N"),"digest":"sha256:$2"}]}
J
}
GOOD=$(sha256sum "$T/web/$N" | cut -d' ' -f1)
python3 -m http.server $API --bind 127.0.0.1 -d "$T/web" > "$T/server.log" 2>&1 & SERVER=$!
start() { (cd "$T/app" && Update__Api=http://127.0.0.1:$API ./$N --Port=$PORT --no-browser >> "$T/app.log" 2>&1 &); }
wait_for() { for _ in $(seq 60); do eval "$1" && return 0; sleep 1; done; echo "FAILED: $2"; ls -la "$T/app"; cat "$T/app.log"; exit 1; }
up() { curl -fs -o /dev/null "http://127.0.0.1:$PORT/"; }
reset() { stop; rm -rf "$T/app"; mkdir "$T/app"; cp "$T/old" "$T/app/$N"; }

echo "1. a damaged download is thrown away"
reset; release 9.9.9 "$(printf '0%.0s' {1..64})"; start
wait_for 'grep -q "Update download failed" "$T/app.log"' "damaged download not refused"
! ls "$T/app" | grep -q update- || { echo "FAILED: damaged file kept"; exit 1; }

echo "2. downloads in the background, keeps running, installs at the next start"
reset; release 9.9.9 "$GOOD"; start
wait_for 'test -f "$T/app/$N.update-9.9.9"' "not downloaded"
up || { echo "FAILED: not running after the download"; exit 1; }
cmp -s "$T/old" "$T/app/$N" || { echo "FAILED: installed without a restart"; exit 1; }
stop; start
wait_for 'cmp -s "$T/web/$N" "$T/app/$N" && up' "not installed at the next start"
wait_for '! ls "$T/app" | grep -q update-' "left-overs"

echo "3. a downloaded version that does not run must not keep the program from opening"
reset; release 1.0.0 "$GOOD"; printf '#!/bin/sh\nexit 1\n' > "$T/app/$N.update-9.9.9"; chmod +x "$T/app/$N.update-9.9.9"; touch "$T/app/$N.update-9.9.9.tried"
start; wait_for up "does not open"
echo "4. a release that was taken back is not kept"
wait_for '! test -f "$T/app/$N.update-9.9.9"' "withdrawn version kept"
echo "All passed"
