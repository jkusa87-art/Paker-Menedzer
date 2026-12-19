#!/usr/bin/env bash
# Fail closed: compare the production APK with the exact publicly released predecessors.
set -euo pipefail
apk="$1"
version="$2"
sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:?Android SDK not found}}"
tools="$(find "$sdk/build-tools" -mindepth 1 -maxdepth 1 -type d | sort -V | tail -1)"
test -x "$tools/apksigner"
test -x "$tools/aapt"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
base="https://github.com/jkusa87-art/Paker-Menedzer/releases/download"
curl --fail --location --retry 3 "$base/v1.2.12/Paker-Menedzer-Android.apk" -o "$tmp/12.apk"
curl --fail --location --retry 3 "$base/v1.2.13/Paker-Menedzer-Android.apk" -o "$tmp/13.apk"
printf '%s  %s\n' b03f486be77be1c5b25952ae3354b6b2c590ab30907e8255d06b5c73b845ea96 "$tmp/12.apk" \
  e47aa77aad77560110a5ede719ff7a7dc02d36b62d6d4c7d3bae6dceb7684cd4 "$tmp/13.apk" | sha256sum -c -
certs() {
  "$tools/apksigner" verify --verbose --print-certs "$1" > "$2.log"
  grep -E '^Signer #[0-9]+ certificate SHA-256 digest:' "$2.log" | awk '{print $NF}' | sort > "$2"
  test -s "$2"
}
certs "$tmp/12.apk" "$tmp/old12"
certs "$tmp/13.apk" "$tmp/old13"
certs "$apk" "$tmp/new"
diff -u "$tmp/old12" "$tmp/new"
diff -u "$tmp/old13" "$tmp/new"
echo "Production signing certificate matches both previous releases:"
cat "$tmp/new"
IFS=. read -r major minor patch <<< "$version"
code=$((major*10000 + minor*100 + patch))
"$tools/aapt" dump badging "$apk" > "$tmp/badging"
grep -F "package: name='io.github.jkusa87art.pakermenedzer' versionCode='$code' versionName='$version'" "$tmp/badging"
python3 - "$apk" <<'PY'
import json, sys, zipfile
with zipfile.ZipFile(sys.argv[1]) as z:
    catalog = json.loads(z.read("assets/apps.json").decode("utf-8-sig"))
    games = [a["game"] for a in catalog["apps"] if a.get("game")]
    assert games, "No games in packaged catalog"
    for game in games:
        path = f"assets/gry/img/{game}.png"
        assert z.read(path).startswith(b"\x89PNG\r\n\x1a\n"), f"Invalid thumbnail: {path}"
    assert z.read("assets/gry/index.html"), "Missing game entry point"
    print(f"Verified packaged catalog, game entry point and {len(games)} PNG thumbnails.")
PY
