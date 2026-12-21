#!/usr/bin/env bash
set -euo pipefail
tools="$(find "$ANDROID_HOME/build-tools" -mindepth 1 -maxdepth 1 -type d | sort -V | tail -1)"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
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

check() {
  certs "apk/$1.apk" "$tmp/$1"
  "$tools/aapt" dump badging "apk/$1.apk" > "$tmp/$1.txt"
  grep -F "package: name='io.github.jkusa87art.pakermenedzer' versionCode='$2' versionName='$3'" "$tmp/$1.txt"
  grep -E '^native-code:.*x86_64' "$tmp/$1.txt"
  if grep -q '^application-debuggable' "$tmp/$1.txt"; then exit 1; fi
  "$tools/aapt" dump permissions "apk/$1.apk" | grep '^uses-permission' | sort -u > "$tmp/$1.permissions"
}
check stable 10225 1.2.25
check new 10313 1.3.13
diff -u "$tmp/stable" "$tmp/new"
comm -13 "$tmp/stable.permissions" "$tmp/new.permissions" > "$tmp/additions"
cat "$tmp/additions"
test ! -s "$tmp/additions"
echo 'Same verified certificate and no additional permissions'
python3 - <<'PY'
import json,zipfile
with zipfile.ZipFile("apk/new.apk") as z:
    apps = json.loads(z.read("assets/apps.json").decode("utf-8-sig"))["apps"]
    caps = {a["id"]: a.get("smartCapabilities", []) for a in apps}
    for app, cap in [("monitor","hardware"), ("speedtest","network"), ("iptv","video-stream")]:
        assert cap in caps[app], (app, caps[app])
    print("New packaged Smart capabilities verified for Monitor, Speedtest and IPTV.")
PY

