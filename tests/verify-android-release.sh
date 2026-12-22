#!/usr/bin/env bash
# Fail closed: compare the production APK with the exact publicly released predecessors.
set -euo pipefail
apk="$1"
version="$2"
if ! [[ "$version" =~ ^[0-9]{1,6}\.[0-9]{1,2}\.[0-9]{1,2}$ ]]; then
  echo "Expected a numeric major.minor.patch version compatible with Android versionCode." >&2
  exit 1
fi
IFS=. read -r major minor patch <<< "$version"
code=$((10#$major*10000 + 10#$minor*100 + 10#$patch))
if (( code <= 10228 || code > 2100000000 )); then
  echo "Expected a supported versionCode above stable 1.2.28." >&2
  exit 1
fi
sdk="${ANDROID_HOME:-${ANDROID_SDK_ROOT:?Android SDK not found}}"
tools="$(find "$sdk/build-tools" -mindepth 1 -maxdepth 1 -type d | sort -V | tail -1)"
test -x "$tools/apksigner"
test -x "$tools/aapt"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
base="https://github.com/jkusa87-art/Paker-Menedzer/releases/download"
curl --fail --location --retry 3 "$base/v1.2.12/Paker-Menedzer-Android.apk" -o "$tmp/12.apk"
curl --fail --location --retry 3 "$base/v1.2.13/Paker-Menedzer-Android.apk" -o "$tmp/13.apk"
curl --fail --location --retry 3 "$base/v1.2.14/Paker-Menedzer-Android.apk" -o "$tmp/14.apk"
curl --fail --location --retry 3 "$base/v1.2.15/Paker-Menedzer-Android.apk" -o "$tmp/15.apk"
curl --fail --location --retry 3 "$base/v1.2.16/Paker-Menedzer-Android.apk" -o "$tmp/16.apk"
curl --fail --location --retry 3 "$base/v1.2.17/Paker-Menedzer-Android.apk" -o "$tmp/17.apk"
curl --fail --location --retry 3 "$base/v1.2.25/Paker-Menedzer-Android.apk" -o "$tmp/25.apk"
curl --fail --location --retry 3 "$base/v1.2.27/Paker-Menedzer-Android.apk" -o "$tmp/27.apk"
curl --fail --location --retry 3 "$base/v1.2.28/Paker-Menedzer-Android.apk" -o "$tmp/28.apk"
printf '%s  %s\n' b03f486be77be1c5b25952ae3354b6b2c590ab30907e8255d06b5c73b845ea96 "$tmp/12.apk" \
  e47aa77aad77560110a5ede719ff7a7dc02d36b62d6d4c7d3bae6dceb7684cd4 "$tmp/13.apk" \
  23211a23738926a381086ce2442ec05b70c1f72efaf163e894d576e04aaef9ed "$tmp/14.apk" \
  ab4b20da9ca61a65e74e5ab1130f11dbdbf281fad3aa81da7990e67207233d6a "$tmp/15.apk" \
  f752379c95e094b1151e15317b064d63312e62548eb283cb479bc24fe10519a9 "$tmp/16.apk" \
  afa17176ee949351e2a6dc82d9e07a2d245d81d5bbcca26604d5c0653d7f66ba "$tmp/17.apk" \
  c75c4ee90e03b53995da99ec175bf43943725f3a78c51d63fc29718157026902 "$tmp/25.apk" \
  e99dede7aaba488eb2fbc008a15b67044a3a846a7a38477945583f46a1eb66eb "$tmp/27.apk" \
  3f38202d05f22be5daa0a970f47a1bd23dd9075243b4911e0995c85ed402ba2e "$tmp/28.apk" | sha256sum -c -
certs() {
  echo "Verifying APK signature: $1"
  "$tools/apksigner" verify --verbose --print-certs "$1" 2>&1 | tee "$2.log"
  python3 - "$2.log" "$2" <<'PY_CERT'
import pathlib, re, sys
log = pathlib.Path(sys.argv[1]).read_text()
# SDK versions differ in whitespace and case. Require a full 256-bit fingerprint.
matches = re.findall(r"^\s*(?:Signer\s+#\d+|V\d+(?:\.\d+)?\s+Signer(?:\s+#\d+)?:)\s+certificate\s+SHA-256\s+digest:\s*([0-9a-fA-F:]+)\s*$", log, re.I | re.M)
digests = sorted({x.replace(":", "").lower() for x in matches})
if not digests or any(not re.fullmatch(r"[a-f0-9]{64}", x) for x in digests):
    raise SystemExit("Unable to extract valid signer certificate SHA-256 from apksigner output.")
pathlib.Path(sys.argv[2]).write_text("\n".join(digests) + "\n")
PY_CERT
}
certs "$tmp/12.apk" "$tmp/old12"
certs "$tmp/13.apk" "$tmp/old13"
certs "$tmp/14.apk" "$tmp/old14"
certs "$tmp/15.apk" "$tmp/old15"
certs "$tmp/16.apk" "$tmp/old16"
certs "$tmp/17.apk" "$tmp/old17"
certs "$tmp/25.apk" "$tmp/old25"
certs "$tmp/27.apk" "$tmp/old27"
certs "$tmp/28.apk" "$tmp/old28"
certs "$apk" "$tmp/new"
diff -u "$tmp/old12" "$tmp/new"
diff -u "$tmp/old13" "$tmp/new"
diff -u "$tmp/old14" "$tmp/new"
diff -u "$tmp/old15" "$tmp/new"
diff -u "$tmp/old16" "$tmp/new"
diff -u "$tmp/old17" "$tmp/new"
diff -u "$tmp/old25" "$tmp/new"
diff -u "$tmp/old27" "$tmp/new"
diff -u "$tmp/old28" "$tmp/new"
echo "Production signing certificate matches 1.2.12 through 1.2.17 and 1.2.25/1.2.27/1.2.28:"
cat "$tmp/new"
"$tools/aapt" dump badging "$tmp/25.apk" > "$tmp/stable-badging"
grep -F "package: name='io.github.jkusa87art.pakermenedzer' versionCode='10225' versionName='1.2.25'" "$tmp/stable-badging"
"$tools/aapt" dump badging "$tmp/27.apk" > "$tmp/previous-badging"
grep -F "package: name='io.github.jkusa87art.pakermenedzer' versionCode='10227' versionName='1.2.27'" "$tmp/previous-badging"
"$tools/aapt" dump badging "$tmp/28.apk" > "$tmp/immediate-badging"
grep -F "package: name='io.github.jkusa87art.pakermenedzer' versionCode='10228' versionName='1.2.28'" "$tmp/immediate-badging"
"$tools/aapt" dump badging "$apk" > "$tmp/badging"
grep -F "package: name='io.github.jkusa87art.pakermenedzer' versionCode='$code' versionName='$version'" "$tmp/badging"
if grep -q '^application-debuggable' "$tmp/badging"; then
  echo "Unexpected debuggable APK." >&2
  exit 1
fi
# Compare declarations, including their SDK qualifiers. Permission removals are allowed.
# Any expansion needs an explicit review of the baseline before distribution.
export LC_ALL=C
"$tools/aapt" dump permissions "$tmp/25.apk" | grep '^uses-permission' | sort -u > "$tmp/stable.permissions"
"$tools/aapt" dump permissions "$apk" | grep '^uses-permission' | sort -u > "$tmp/new.permissions"
comm -13 "$tmp/stable.permissions" "$tmp/new.permissions" > "$tmp/added"
if test -s "$tmp/added"; then
  echo "Permission changes since 1.2.25 require review." >&2
  cat "$tmp/added" >&2
  exit 1
fi
echo "No extra Android permission declarations since 1.2.25."
"$tools/aapt" dump permissions "$tmp/27.apk" | grep '^uses-permission' | sort -u > "$tmp/previous.permissions"
comm -13 "$tmp/previous.permissions" "$tmp/new.permissions" > "$tmp/added-previous"
if test -s "$tmp/added-previous"; then
  echo "Permission changes since the last stable Manager require review." >&2
  cat "$tmp/added-previous" >&2
  exit 1
fi
echo "No extra Android permission declarations since 1.2.27."
"$tools/aapt" dump permissions "$tmp/28.apk" | grep '^uses-permission' | sort -u > "$tmp/immediate.permissions"
comm -13 "$tmp/immediate.permissions" "$tmp/new.permissions" > "$tmp/added-immediate"
if test -s "$tmp/added-immediate"; then
  echo "Permission changes since immediate stable 1.2.28 require review." >&2
  cat "$tmp/added-immediate" >&2
  exit 1
fi
echo "No extra Android permission declarations since 1.2.28."
python3 - "$apk" <<'PY'
import json, sys, zipfile
with zipfile.ZipFile(sys.argv[1]) as z:
    catalog = json.loads(z.read("assets/apps.json").decode("utf-8-sig"))
    for id, repo, package, asset in (
        ("paker", "jkusa87-art/Paker", "io.github.jkusa87art.paker", "Paker-Android.apk"),
        ("pdf-reader", "jkusa87-art/PDF-Reader-by-Paker", "io.github.jkusa87art.pakerreader", "PDFReader-Android.apk"),
        ("pdf-editor", "jkusa87-art/PDF-Editor-by-Paker", "io.github.jkusa87art.pakereditor", "PDFEditor-Android.apk"),
    ):
        entries = [a for a in catalog["apps"] if a.get("id") == id]
        assert len(entries) == 1, f"Missing or duplicate packaged catalogue {id}"
        entry = entries[0]
        assert entry.get("repo") == repo, f"Wrong repo {id}"
        assert entry.get("android") == {"package": package, "asset": asset}, f"Wrong Android assets {id}"
    games = [a["game"] for a in catalog["apps"] if a.get("game")]
    assert games, "No games in packaged catalog"
    for game in games:
        path = f"assets/gry/img/{game}.png"
        assert z.read(path).startswith(b"\x89PNG\r\n\x1a\n"), f"Invalid thumbnail: {path}"
    assert z.read("assets/gry/index.html"), "Missing game entry point"
    print(f"Verified packaged catalog, game entry point and {len(games)} PNG thumbnails.")
PY
