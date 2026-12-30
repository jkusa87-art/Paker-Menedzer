#!/bin/bash
# Paker-Menedzer-Linux.AppImage w bieżącym folderze repozytorium. Użycie: PakerMenedzerLinux/packaging/appimage.sh
# Statyczny program startowy AppImage działa bez starej biblioteki libfuse2 (np. w Ubuntu 22.04 i nowszych).
set -euo pipefail
cd "$(dirname "$0")/../.."
W="$(mktemp -d)"; trap 'rm -rf "$W"' EXIT
A="$W/AppDir"; mkdir -p "$A/usr/bin"
dotnet publish PakerMenedzerLinux/PakerMenedzerLinux.csproj -c Release -r linux-x64 --self-contained true -p:DebugType=none -o "$A/usr/bin"
cp PakerMenedzerLinux/Assets/menedzer.png "$A/paker-menedzer.png"
cat > "$A/paker-menedzer.desktop" <<D
[Desktop Entry]
Type=Application
Name=Paker App Manager
Name[pl]=Menedżer aplikacji Paker
Exec=paker-menedzer
Icon=paker-menedzer
Categories=Utility;
Terminal=false
D
cat > "$A/AppRun" <<'R'
#!/bin/sh
exec "$(dirname "$(readlink -f "$0")")/usr/bin/paker-menedzer" "$@"
R
chmod 755 "$A/AppRun" "$A/usr/bin/paker-menedzer"
chmod -R a+rX "$A"
get(){ curl -fsSL --retry 3 -o "$W/$2" "https://github.com/AppImage/$1"; }
get appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage tool
get type2-runtime/releases/download/continuous/runtime-x86_64 runtime
chmod 755 "$W/tool"
(cd "$W" && APPIMAGE_EXTRACT_AND_RUN=1 ARCH=x86_64 ./tool --no-appstream --runtime-file runtime AppDir out.AppImage)
mv "$W/out.AppImage" Paker-Menedzer-Linux.AppImage
chmod 755 Paker-Menedzer-Linux.AppImage
ls -l Paker-Menedzer-Linux.AppImage
