#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")" && pwd)"
out="$1"
mkdir -p "$out/classes" "$out/dex"
bt="$(find "$ANDROID_HOME/build-tools" -mindepth 1 -maxdepth 1 -type d | sort -V | tail -1)"
platform="$ANDROID_HOME/platforms/android-35/android.jar"
javac -source 8 -target 8 -classpath "$platform" -d "$out/classes" "$root/ReadPdf.java"
"$bt/d8" --lib "$platform" --min-api 26 --output "$out/dex" "$out/classes/test/paker/ps012/ReadPdf.class"
"$bt/aapt" package -f -M "$root/AndroidManifest.xml" -I "$platform" -F "$out/unsigned.apk"
(cd "$out/dex"; "$bt/aapt" add "$out/unsigned.apk" classes.dex)
"$bt/zipalign" -f 4 "$out/unsigned.apk" "$out/aligned.apk"
keytool -genkeypair -keystore "$out/test.jks" -storepass testonly -keypass testonly -alias fixture -keyalg RSA -keysize 2048 -validity 10 -dname 'CN=PS012 disposable test fixture'
"$bt/apksigner" sign --ks "$out/test.jks" --ks-pass pass:testonly --key-pass pass:testonly --out "$out/competitor.apk" "$out/aligned.apk"
"$bt/apksigner" verify "$out/competitor.apk"
