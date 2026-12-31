#!/bin/bash
# Próba Pulpitu na Linuxie: klika myszą i klawiaturą w prawdziwym oknie, z udawanym Dyskiem Google. $1 = plik programu (-p:PulpitTest=true), $2 = folder na zdjęcia
set -uo pipefail
B="$(readlink -f "$1")"; Z="$2"; mkdir -p "$Z"; export HOME="$(mktemp -d)" LANG=pl_PL.UTF-8; unset XDG_DATA_HOME XDG_CONFIG_HOME XDG_CACHE_HOME
D="$HOME/Documents/Pulpit Paker"; mkdir -p "$HOME/bin" "$HOME/.config"; bad=0; n=0; echo "{\"theme\":\"${MOTYW:-dark}\"}" > "$HOME/.config/paker-menedzer.json"
printf '#!/bin/sh\necho "$1" >> "$HOME/otwarte"\n' > "$HOME/bin/xdg-open"; chmod +x "$HOME/bin/xdg-open"; export PATH="$HOME/bin:$PATH"
for a in office notatnik pdf-reader; do p="$HOME/.local/share/paker/programy/$a"; mkdir -p "$p"; printf '#!/bin/sh\necho "'$a' $*" >> "%s/otwarte"\n' "$HOME" > "$p/x.AppImage"; chmod +x "$p/x.AppImage"; echo '{"version":"999.0.0","file":"x.AppImage","electron":false}' > "$p/program.json"; done
ok() { if eval "$1"; then echo " OK   $2"; else echo " BŁĄD $2"; bad=1; fi; }
shot() { n=$((n+1)); import -window root "$Z/$(printf %02d $n)-$1.png"; }
at() { xdotool mousemove --window $w $1 $2; sleep .2; }
click() { at $1 $2; xdotool click ${3:-1}; sleep .7; }
twice() { at $1 $2; xdotool click --repeat 2 --delay 90 1; sleep 1; }
drag() { at $1 $2; xdotool mousedown 1; for i in 1 2 3 4 5 6; do xdotool mousemove --window $w $(($1+($3-$1)*i/6)) $(($2+($4-$2)*i/6)); sleep .05; done; sleep .2; [ -n "${5:-}" ] && shot "$5"; xdotool mouseup 1; sleep 1; }
cell() { python3 - "$HOME/.local/share/paker/pulpit.json" "$1" <<'P'
import json,sys
l=json.load(open(sys.argv[1]))['Layout']; c=l['Sizes'][l['Used'][-1]]; k=next((v for k,v in c.items() if k.lower()==sys.argv[2].lower()),[0,0]); print(k[0]*104+52,k[1]*104+30)
P
}
icon() { read -r a b < <(cell "$1"); echo $((a)) $((b+TOP)); }
which openbox >/dev/null && { openbox 2>/dev/null & sleep 1; }
"$B" 2>"$HOME/bledy" & P=$!; sleep 14
win() { w=$(xdotool search --onlyvisible --name "aplikacji Paker" | tail -1); }; win
click 130 116; sleep 2; TOP=140; shot pierwszy-start
ok '[ -d "$D/.kosz" ]' 'folder Pulpitu w Dokumentach'; ok '[ -f "$D/office.pakerapp" ]' 'ikony zainstalowanych programów'
twice $(icon office.pakerapp); ok 'grep -q "^office" "$HOME/otwarte"' 'dwuklik uruchamia program'
echo tresc > "$D/raport.txt"; echo x > "$D/umowa.docx"; convert -size 300x200 gradient:orange-blue "$D/zdjęcie.png"; mkdir "$D/Faktury"; sleep 2; shot pliki-z-zewnatrz
twice $(icon umowa.docx); ok 'grep -q "^office .*umowa.docx" "$HOME/otwarte"' 'dokument otwiera Office'; twice $(icon raport.txt); ok 'grep -q "^/.*raport.txt" "$HOME/otwarte"' 'inny plik otwiera system'
s=$(icon raport.txt); drag $s 676 $((TOP+240)) przeciaganie; ok '[ "$(icon raport.txt)" != "'"$s"'" ]' 'ikona przestawiona'; shot po-przestawieniu
drag $(icon raport.txt) $(icon Faktury); ok '[ -f "$D/Faktury/raport.txt" ]' 'plik w folderze'
twice $(icon Faktury); shot okno-folderu; xdotool key Escape; sleep .5
click $(icon umowa.docx); xdotool key F2; sleep 1.5; shot zmiana-nazwy; xdotool type "kontrakt"; sleep .3; xdotool key Return; sleep 1.5; ok '[ -f "$D/kontrakt.docx" ]' 'zmiana nazwy'
drag $(icon zdjęcie.png) $(icon :kosz); ok '[ ! -f "$D/zdjęcie.png" ]' 'plik w koszu'; twice $(icon :kosz); shot kosz
click 700 $((TOP+300)) 3; xdotool key Escape; sleep .3; xdotool key Escape; sleep .5
click 720 $((TOP+430)) 3; shot menu-pulpitu; xdotool key Escape; sleep .5
click $(icon kontrakt.docx) 3; shot menu-pliku; xdotool key Escape; sleep .5
at 720 $((TOP+430)); xdotool key ctrl+f; sleep 2; xdotool type kontr; sleep 1; shot szukanie; xdotool key Escape; sleep .6
python3 - "$HOME" <<'P'
import json,sys
P=[{"Id":i,"Kind":k,"Color":c,"Text":t,"Hands":False,"Places":p} for i,k,c,t,p in [("a","zegar","","",{"11x5":[980,16,240,104,1240,560]}),("b","kalendarz","","",{"11x5":[968,132,252,244,1240,560]}),("c","karteczka","niebieski","Kupić mleko\ni chleb",{"11x5":[700,30,208,180,1240,560]})]]
json.dump(P,open(sys.argv[1]+"/dodatki.json","w"))
P
sleep 7; shot chmura; ok '[ -s "$HOME/.local/share/paker/pulpit-sync.json" ]' 'synchronizacja z Dyskiem Google'; ok 'grep -q "Faktury/raport.txt" "$HOME/.local/share/paker/pulpit-sync.json"' 'plik z folderu na Dysku'
kill $P; sleep 1; cp "$HOME/dodatki.json" "$HOME/.local/share/paker/pulpit-dodatki.json"; "$B" 2>>"$HOME/bledy" & P=$!; sleep 9; win; click 130 116; sleep 2; shot dodatki
s=$(icon Faktury); click 760 $((TOP+130)); xdotool key End; xdotool type " i maslo"; sleep .4; click 600 $((TOP+480)); sleep 5; ok 'grep -q maslo "$HOME/.local/share/paker/pulpit-dodatki.json"' 'tekst karteczki zapisany'
xdotool key F11; sleep 2; shot pelny-ekran; xdotool key F11; sleep 1.5; shot po-powrocie
kill $P 2>/dev/null; echo '--- błędy programu'; grep -v '^$' "$HOME/bledy" | head -20; ls -la "$D"; exit $bad
