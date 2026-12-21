#!/usr/bin/env bash
set -euo pipefail
app=io.github.jkusa87art.filemanager
apk=file-manager/android/app/build/outputs/apk
adb install "$apk/debug/app-debug.apk"
adb install -t "$apk/androidTest/debug/app-debug-androidTest.apk"
adb shell am instrument -w "$app.test/$app.PackSmoke" | tee "$RUNNER_TEMP/pack-test.log"
grep -F 'PACK_SMOKE_PASS' "$RUNNER_TEMP/pack-test.log"
adb exec-out cat /sdcard/Download/Paker.pakerpack.json > "$RUNNER_TEMP/pack.json"
printf '%s' '{"format":1,"apps":["office"]}' | cmp - "$RUNNER_TEMP/pack.json"
echo 'Verified exact SDK bytes from File Manager SAF picker'
