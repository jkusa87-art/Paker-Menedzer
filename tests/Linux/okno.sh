#!/bin/bash
# Uruchamia gotowy AppImage w pustym folderze domowym: okno ma działać 15 s, a program dodać się do menu.
set -euo pipefail
f="$(readlink -f "$1")"; H="$(mktemp -d)"
export HOME="$H" APPIMAGE_EXTRACT_AND_RUN=1 LANG=pl_PL.UTF-8
unset XDG_DATA_HOME XDG_CONFIG_HOME XDG_CACHE_HOME
test "$("$f" --version)" = "$2"
xvfb-run -a -s "-screen 0 1100x720x24" timeout 15 "$f" 2>"$H/bledy" && kod=0 || kod=$?
cat "$H/bledy"; test "$kod" = 124
d="$H/.local/share/applications/paker-menedzer.desktop"
desktop-file-validate "$d"; grep -q '^Name\[pl\]=Menedżer aplikacji Paker$' "$d"
cmp "$f" "$H/.local/share/paker/Paker-Menedzer-Linux.AppImage"
test -s "$H/.cache/paker-menedzer/apps.json"
echo "Okno działa, pozycja w menu dodana."; rm -rf "$H"
