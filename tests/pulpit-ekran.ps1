# Uruchamia Menedżera na Pulpicie Paker i obsługuje go prawdziwą myszą i klawiaturą. Zdjęcia i wynik trafiają do $Out.
param([string]$Exe, [string]$Out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class M { [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] public static extern void mouse_event(uint f,int x,int y,int d,UIntPtr e); [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); }'
[M]::SetProcessDPIAware() | Out-Null
New-Item -ItemType Directory -Force $Out | Out-Null
$root = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Pulpit Paker'
$cfg = Join-Path $env:LOCALAPPDATA 'Paker\Menedzer'
New-Item -ItemType Directory -Force $cfg | Out-Null
New-Item -Force 'HKCU:\Software\Paker\Menedzer' | Out-Null
Set-ItemProperty 'HKCU:\Software\Paker\Menedzer' Language 'pl'; Set-ItemProperty 'HKCU:\Software\Paker\Menedzer' Theme 'dark'
$script:n = 0
function Shot($name) { Start-Sleep -Milliseconds 700; $b = [Windows.Forms.SystemInformation]::VirtualScreen; $i = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0,0,0,0,$i.Size); $script:n++; $i.Save((Join-Path $Out ('{0:00}-{1}.png' -f $script:n, $name))); $g.Dispose(); $i.Dispose() }
function Move-To($x,$y) { [M]::SetCursorPos($x,$y) | Out-Null; [M]::mouse_event(1,1,0,0,[UIntPtr]::Zero); Start-Sleep -Milliseconds 60 }
function Down { [M]::mouse_event(2,0,0,0,[UIntPtr]::Zero); Start-Sleep -Milliseconds 60 }
function Up { [M]::mouse_event(4,0,0,0,[UIntPtr]::Zero); Start-Sleep -Milliseconds 60 }
function Click($x,$y) { Move-To $x $y; Down; Up; Start-Sleep -Milliseconds 700 }
function Double($x,$y) { Move-To $x $y; Down; Up; Down; Up; Start-Sleep -Milliseconds 900 }
function Right($x,$y) { Move-To $x $y; [M]::mouse_event(8,0,0,0,[UIntPtr]::Zero); [M]::mouse_event(16,0,0,0,[UIntPtr]::Zero); Start-Sleep -Milliseconds 700 }
function Drag($a,$b) { Move-To $a[0] $a[1]; Down; for ($k=1; $k -le 12; $k++) { Move-To ($a[0]+($b[0]-$a[0])*$k/12) ($a[1]+($b[1]-$a[1])*$k/12) }; Start-Sleep -Milliseconds 300; Up; Start-Sleep -Milliseconds 1200 }
function Keys($k) { [Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds 700 }
function At($c,$r) { return @((10+104*$c+49), (10+104*$r+30)) }
$script:bad = 0
function Check($ok,$what) { if ($ok) { "OK   $what" } else { $script:bad++; "BŁĄD $what" } }
function Launch { $script:p = Start-Process $Exe '--pulpit' -PassThru; Start-Sleep 25; if ($script:p.HasExited) { Shot 'zamkniety'; throw "Program się zamknął: $($script:p.ExitCode)" } }

# udawane programy: notatnik zainstalowany, Office tylko jako skrót z innego komputera
$uninst = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\'
$cat = (Get-Content (Join-Path $PSScriptRoot '..\PakerMenedzer\apps.json') -Raw | ConvertFrom-Json).apps; $note = ($cat | Where-Object id -eq 'notepad').uninstallKey
function Install-Fake($key) { New-Item -Force ($uninst + $key) | Out-Null; Set-ItemProperty ($uninst + $key) DisplayVersion '99.0.0'; Set-ItemProperty ($uninst + $key) DisplayIcon "$env:WINDIR\notepad.exe" }
if (!$note) { throw 'Brak notatnika w apps.json' }
Install-Fake $note; New-Item -ItemType Directory -Force $root | Out-Null; Set-Content (Join-Path $root 'office.pakerapp') '{"app":"office"}'

# 1. pierwsze uruchomienie: pulpit zakłada się sam, ikony mają tylko zainstalowane programy
Launch; Shot 'pierwszy-start'
Check (Test-Path (Join-Path $root 'notepad.pakerapp')) 'zainstalowany program ma ikonę'
Check (((Get-ChildItem $root -Filter *.pakerapp).Name -join ',') -eq 'notepad.pakerapp,office.pakerapp') 'bez skrótów do niezainstalowanych'
$seen = ((Get-Content (Join-Path $cfg 'pulpit.json') | ConvertFrom-Json).Layout.Sizes.PSObject.Properties.Value | ForEach-Object { $_.PSObject.Properties.Name })
Check ($seen -contains 'notepad.pakerapp' -and $seen -notcontains 'office.pakerapp') 'niezainstalowany Office ukryty na Pulpicie'
Keys '^f'; Keys 'office'; Start-Sleep 2; Shot 'szukanie-tylko-zainstalowane'; Keys '{ESC}'
Remove-Item (Join-Path $root 'office.pakerapp')
Check (((Get-Item (Join-Path $root '.kosz') -Force).Attributes -band 2) -eq 2) 'ukryty kosz'
Stop-Process -Id $p.Id; Start-Sleep 2

# 2. znany układ ikon
@{ Root=$root; Wallpaper='noc'; Seeded=$true; Cells=@{ ':dokumenty'=@(0,0); ':dysk'=@(0,1); ':zdjecia'=@(0,2); ':kosz'=@(8,5); 'Faktury'=@(3,1); 'umowa.docx'=@(3,2); 'notatka.txt'=@(4,2); 'usun mnie.pdf'=@(5,2); 'zdjecie.png'=@(4,1) } } | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $cfg 'pulpit.json') -Encoding utf8NoBOM
$log = Join-Path $cfg 'pulpit-historia.json'; $t = (Get-Date).ToUniversalTime().ToString('o')
Set-Content $log ('[{"Time":"' + $t + '","Kind":0,"Path":"umowa.docx","Folder":false,"Detail":""},{"Time":"' + $t + '","Kind":3,"Path":"notatka.txt","Folder":false,"Detail":""}]') -Encoding utf8NoBOM
Launch; Keys '{F11}'
New-Item -ItemType Directory (Join-Path $root 'Faktury') | Out-Null
foreach ($f in 'umowa.docx','notatka.txt','usun mnie.pdf') { Set-Content (Join-Path $root $f) 'x' }
$i = New-Object Drawing.Bitmap 400,260; $g = [Drawing.Graphics]::FromImage($i); $g.Clear([Drawing.Color]::SteelBlue); $g.FillEllipse([Drawing.Brushes]::Gold,250,30,90,90); $g.Dispose(); $i.Save((Join-Path $root 'zdjecie.png')); $i.Dispose()
Start-Sleep 2; Shot 'pelny-ekran-pliki-z-zewnatrz'

Drag (At 3 2) (At 3 1); Check (Test-Path (Join-Path $root 'Faktury\umowa.docx')) 'przeciągnięcie do folderu'
Drag (At 5 2) (At 8 5); Check (!(Test-Path (Join-Path $root 'usun mnie.pdf')) -and (Get-ChildItem (Join-Path $root '.kosz') -Recurse -Filter 'usun mnie.pdf')) 'przeciągnięcie do kosza'
Drag (At 4 2) (At 6 0); function Cell($name,$cols,$rows) { ((Get-Content (Join-Path $cfg 'pulpit.json') | ConvertFrom-Json).Layout.Sizes."${cols}x$rows".$name -join ',') }
Start-Sleep 1; Check ((Cell 'notatka.txt' 9 6) -eq '6,0') 'przestawienie ikony'
Check ((Cell 'zdjecie.png' 9 6) -eq '4,1' -and (Cell ':kosz' 9 6) -eq '8,5' -and (Cell 'Faktury' 9 6) -eq '3,1') 'układ ze starszej wersji przeniesiony'
# małe okno nie może zepsuć układu pełnego ekranu, a nowy plik niczego nie przesuwa
$before = (Get-Content (Join-Path $cfg 'pulpit.json') | ConvertFrom-Json).Layout.Sizes.'9x6' | ConvertTo-Json
Keys '{F11}'; Start-Sleep 2; Shot 'male-okno'; Drag @(59,280) @(790,390); Start-Sleep 1; Keys '{F11}'; Start-Sleep 2
Set-Content (Join-Path $root 'aaa nowy.txt') 'x'; Start-Sleep 2; Shot 'po-powrocie'
$j = (Get-Content (Join-Path $cfg 'pulpit.json') | ConvertFrom-Json).Layout.Sizes; $old = $before | ConvertFrom-Json
$small = $j.PSObject.Properties | Where-Object { $_.Name -match '^9x[2-5]$' } | Select-Object -First 1 # niższa belka = więcej rzędów
Check ($small -and ($small.Value.':kosz' -join ',') -ne ($j.'9x6'.':kosz' -join ',')) 'osobny układ dla małego okna'
Check (!($old.PSObject.Properties | Where-Object { ($j.'9x6'.($_.Name) -join ',') -ne ($_.Value -join ',') })) 'układ pełnego ekranu bez zmian'
Remove-Item (Join-Path $root 'aaa nowy.txt'); Start-Sleep 1
Click 590 560; Keys 'faktury'; Start-Sleep 2; Shot 'szukanie'; Keys '{ENTER}'; Start-Sleep 1; Shot 'szukanie-wynik'; Click 819 100; Start-Sleep 1
$q = At 6 0; Click $q[0] $q[1]; Keys '{F2}'; Shot 'zmiana-nazwy'; Keys 'lista{ENTER}'; Check (Test-Path (Join-Path $root 'lista.txt')) 'zmiana nazwy'
Keys '^c'; $q = At 3 1; Double $q[0] $q[1]; Start-Sleep 1; Keys '^v'; Start-Sleep 1; Check ((Test-Path (Join-Path $root 'Faktury\lista.txt')) -and (Test-Path (Join-Path $root 'lista.txt'))) 'kopiuj i wklej w folderze'
Shot 'okno-folderu'
$q = At 8 5; Double $q[0] $q[1]; Shot 'kosz'
Right 278 190; Keys '{DOWN}{ENTER}'; Start-Sleep 1; Check (Test-Path (Join-Path $root 'usun mnie.pdf')) 'przywrócenie z kosza'
$q = At 6 5; Right $q[0] $q[1]; Shot 'menu'; Keys '{DOWN}{RIGHT}'; Shot 'menu-nowy'; Keys '{ENTER}'; Start-Sleep 1; Keys 'Moje{ENTER}'; Check (Test-Path (Join-Path $root 'Moje') -PathType Container) 'nowy folder z menu'
$q = At 5 5; Right $q[0] $q[1]; Keys '{DOWN}{RIGHT}{DOWN}{ENTER}'; Start-Sleep 1; Keys '{ENTER}'; Check ((Get-Item (Join-Path $root 'Dokument.docx') -ErrorAction SilentlyContinue).Length -gt 500) 'nowy dokument'
Click 878 702; Shot 'menu-chmury'; Keys '{DOWN}{ENTER}'; Shot 'pytanie-o-dysk'; Keys '{ENTER}'
Check (!(Test-Path (Join-Path $cfg 'pulpit-google.bin'))) 'bez zgody nic nie łączy'
Click 878 702; Keys '{UP}{ENTER}'; Start-Sleep 1; Shot 'historia-synchronizacji'; Keys '{ESC}'; Start-Sleep 1; $p.Refresh(); Check (!$p.HasExited -and (Test-Path $log)) 'historia otwarta i zamknięta'
# Sejf: założenie, klucz awaryjny, wkładanie, edycja w innym programie, zamykanie i hasła
function Cell-At($name) { $c = (Cell $name 9 6) -split ','; return (At ([int]$c[0]) ([int]$c[1])) }
$desk = Join-Path $cfg 'sejf-otwarte'; Click 848 132; Click 816 100
Set-Content (Join-Path $root 'tajne.txt') 'TAJNA TRESC'; Start-Sleep 3; $file = Cell-At 'tajne.txt'
$q = At 7 4; Right $q[0] $q[1]; Keys '{DOWN}{RIGHT}{UP}'; Shot 'menu-nowy-sejf'; Keys '{ENTER}'; Start-Sleep 1
Keys 'krotkie{TAB}krotkie{ENTER}'; Shot 'sejf-za-krotkie-haslo'
Keys '+{TAB}'; Keys '^a'; Keys 'haslo testowe 1'; Keys '{TAB}'; Keys '^a'; Keys 'haslo testowe 1'; Keys '{ENTER}'; Start-Sleep 5
Keys '^a'; Keys '^c'; $key = [Windows.Forms.Clipboard]::GetText(); Shot 'klucz-awaryjny'; Check ($key -match '^([0-9A-Z]{4}-){7}[0-9A-Z]{4}$') 'klucz awaryjny na ekranie'
Keys '%{F4}'; Shot 'klucz-bez-potwierdzenia'; Keys '{TAB} '; Keys '{ENTER}'; Start-Sleep 2; Shot 'pusty-sejf'
$safe = Get-ChildItem $root -Directory -Filter 'Sejf *.pakersejf'; Check ($safe.Count -eq 1) 'folder Sejfu'
Drag $file @(512,320); Start-Sleep 2; Shot 'sejf-pytanie-o-oryginal'; Keys '{LEFT}{ENTER}'; Start-Sleep 2; Shot 'plik-w-sejfie'
Check (!(Test-Path (Join-Path $root 'tajne.txt')) -and (Get-ChildItem $safe.FullName -Filter '*.dane').Count -eq 1 -and !(Get-ChildItem (Join-Path $root '.kosz') -Recurse -Filter 'tajne*')) 'plik zaszyfrowany, oryginał usunięty'
Check (!(Get-ChildItem $safe.FullName | Where-Object { [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($_.FullName)) -match 'TAJNA|tajne' })) 'na dysku nic jawnego'
Double 246 158; Start-Sleep 4; $copy = Get-ChildItem $desk -Recurse -Filter 'tajne.txt' | Select-Object -First 1; Shot 'otwarty-w-innym-programie'
Check ($copy -and (Get-Content $copy.FullName) -eq 'TAJNA TRESC') 'otwarcie w innym programie'
$blob = (Get-ChildItem $safe.FullName -Filter '*.dane').Name; Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process; Set-Content $copy.FullName 'POPRAWIONE'; Start-Sleep 6
Check ((Get-ChildItem $safe.FullName -Filter '*.dane').Name -ne $blob) 'zmiana wróciła do Sejfu'; Shot 'po-edycji'
Right 500 400; Shot 'menu-sejfu'; Keys '{ESC}'; Start-Sleep 1
Click 816 100; Start-Sleep 2; Shot 'sejf-zamkniety'; Check (!(Get-ChildItem $desk -Recurse -File)) 'po zamknięciu nie ma odszyfrowanych kopii'
$q = Cell-At $safe.Name; Double $q[0] $q[1]; Start-Sleep 1; Keys 'zle haslo 12{ENTER}'; Start-Sleep 3; Shot 'zle-haslo'
$old = Get-Content (Join-Path $safe.FullName 'klucz.json') -Raw; Keys '{TAB}{TAB}{ENTER}'; Start-Sleep 1; Shot 'otwieranie-kluczem'
Keys $key.ToLower(); Keys '{TAB}nowe haslo 22{TAB}nowe haslo 22{ENTER}'; Start-Sleep 5; Shot 'otwarty-kluczem'; Check ((Get-Content (Join-Path $safe.FullName 'klucz.json') -Raw) -ne $old) 'nowe hasło po użyciu klucza awaryjnego'
Drag @(246,158) $file; Start-Sleep 2; Shot 'wyjete-na-pulpit'; Check ((Get-Content (Join-Path $root 'tajne.txt') -ErrorAction SilentlyContinue) -eq 'POPRAWIONE' -and (Get-ChildItem $safe.FullName -Filter '*.dane').Count -eq 1) 'wyjęcie kopii na pulpit'
Click 816 100; Start-Sleep 1; $q = Cell-At $safe.Name; Double $q[0] $q[1]; Start-Sleep 1; Keys 'nowe haslo 22{ENTER}'; Start-Sleep 4; Shot 'otwarty-nowym-haslem'
Right 500 400; Keys '{UP}{UP}{UP}{UP}{RIGHT}'; Shot 'menu-bezczynnosc'; Keys '{ENTER}'; Check ((Get-Content (Join-Path $cfg 'pulpit.json') | ConvertFrom-Json).VaultMinutes -eq 1) 'zamykanie po minucie ustawione'
Double 246 158; Start-Sleep 4; Check ([bool](Get-ChildItem $desk -Recurse -Filter 'tajne.txt')) 'plik otwarty przed bezczynnością'
Start-Sleep 75; Check (!(Get-ChildItem $desk -Recurse -File)) 'Sejf sam zamknął się po bezczynności i usunął kopię'; Get-Process notepad -ErrorAction SilentlyContinue | Stop-Process; Start-Sleep 1; Shot 'po-bezczynnosci'

# PIN
$q = At 7 5; Right $q[0] $q[1]; Keys '{UP}{UP}{UP}{RIGHT}'; Shot 'menu-pin'; Keys '{ENTER}'; Start-Sleep 1; Keys '2580{TAB}2580'; Shot 'ustawianie-pin'; Keys '{ENTER}'; Start-Sleep 1
$pin = Join-Path $cfg 'pulpit-pin.json'; Check ((Test-Path $pin) -and (Get-Content $pin -Raw) -notmatch '2580') 'PIN zapisany jako skrót'
Right $q[0] $q[1]; Keys '{UP}{UP}{UP}{RIGHT}{ENTER}'; Start-Sleep 1; Shot 'zablokowany'; Keys '^f'; Keys '1111{ENTER}'; Shot 'zly-pin'; Keys '2580{ENTER}'; Start-Sleep 1; Shot 'odblokowany'
# karteczka, zegar, kalendarz i ramka
function Layout { (Get-Content (Join-Path $cfg 'pulpit.json') -Raw | ConvertFrom-Json).Layout }
$q = At 4 3; Right $q[0] $q[1]; Keys '{DOWN}{DOWN}{DOWN}{RIGHT}'; Shot 'menu-dodaj'; Keys '{ENTER}'; Start-Sleep 1; Keys 'Kupic mleko{ENTER}i chleb'; Start-Sleep 2
$extra = Join-Path $cfg 'pulpit-dodatki.json'; Check ((Test-Path $extra) -and (Get-Content $extra -Raw | ConvertFrom-Json)[0].Text -eq "Kupic mleko`r`ni chleb") 'karteczka zapisana'; Shot 'karteczka'
$q = At 3 5; Right $q[0] $q[1]; Keys '{DOWN}{DOWN}{DOWN}{RIGHT}{DOWN}{DOWN}{ENTER}'; Start-Sleep 1; Right $q[0] $q[1]; Keys '{DOWN}{DOWN}{DOWN}{RIGHT}{DOWN}{DOWN}{DOWN}{ENTER}'; Start-Sleep 2; Shot 'zegar-i-kalendarz'
Drag @(500,362) @(500,262); Start-Sleep 2; Shot 'karteczka-przesunieta'; Check ((Cell 'usun mnie.pdf' 9 6) -ne '5,2' -and (Cell 'Faktury' 9 6) -eq '3,1' -and (Cell 'lista.txt' 9 6) -eq '6,0') 'ikona spod karteczki przeszła obok, reszta stoi'
Drag @(305,108) @(520,215); Shot 'zaznaczone'; $q = At 3 1; Right $q[0] $q[1]; Keys '{UP}'; Shot 'menu-ramka'; Keys '{ENTER}'; Start-Sleep 1; Keys 'Praca{ENTER}'; Start-Sleep 2; Shot 'ramka'
$f = (Layout).Frames[0]; Check ($f.Title -eq 'Praca' -and $f.Items.Count -eq 2 -and $f.Items -contains 'Faktury') 'ramka z zaznaczonych ikon'
Drag @(420,122) @(212,434); Start-Sleep 2; Shot 'ramka-przesunieta'; Check ((Cell 'Faktury' 9 6) -eq '1,4' -and (Cell 'zdjecie.png' 9 6) -eq '2,4') 'ikony jadą razem z ramką'
Drag @(312,520) @(416,624); Start-Sleep 2; Check (((Layout).Frames[0].Places.'9x6' -join ',') -eq '1,4,3,2') 'zmiana rozmiaru ramki'
$q = Cell-At 'lista.txt'; Drag $q (At 3 4); Start-Sleep 2; Shot 'plik-w-ramce'; Check ((Layout).Frames[0].Items -contains 'lista.txt') 'plik włożony do ramki'
$q = Cell-At 'lista.txt'; Right $q[0] $q[1]; Shot 'menu-pliku'; Keys '{DOWN}{DOWN}{RIGHT}'; Shot 'zrob-z-tym-plikiem'; Keys '{LEFT}{DOWN}{ENTER}'; Shot 'wersje-bez-dysku'; Start-Sleep 7
# do czasu weryfikacji Google funkcja jest widoczna tylko z zapisaną zgodą; tu wystarczy sam plik
$q = Cell-At ':zdjecia'; Right $q[0] $q[1]; Shot 'menu-zdjecia-bez-zgody'; Keys '{ESC}'; Set-Content (Join-Path $cfg 'pulpit-zdjecia.bin') 'x'
Right $q[0] $q[1]; Shot 'menu-zdjecia'; Keys '{DOWN}{DOWN}{ENTER}'; Start-Sleep 1; Shot 'zdjecia-google'; Keys '{ESC}'; Remove-Item (Join-Path $cfg 'pulpit-zdjecia.bin'); Start-Sleep 1
Click 50 702; Shot 'menu-paker'; Keys '{ESC}{ESC}'; Shot 'pasek'; Keys '{F11}'; Shot 'zwykle-okno'
$p.Refresh(); Check (!$p.HasExited -and $p.MainWindowTitle -eq 'Menedżer aplikacji Paker') "program działa do końca ($($p.MainWindowTitle))"
Stop-Process -Id $p.Id -ErrorAction SilentlyContinue; Start-Sleep 2
Launch; Shot 'start-z-pinem'; Keys '2580{ENTER}'; Start-Sleep 1; Shot 'start-po-pinie'; Keys '{F11}'; Start-Sleep 2; Shot 'po-ponownym-starcie'; Check ((Layout).Frames[0].Items.Count -eq 3 -and (Cell 'Faktury' 9 6) -eq '1,4') 'ramka po ponownym uruchomieniu'
function Alive($what) { $p.Refresh(); Check (!$p.HasExited) "program działa: $what"; if ($p.HasExited) { "kod wyjścia: $($p.ExitCode)"; Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = (Get-Date).AddMinutes(-3) } -ErrorAction SilentlyContinue | Where-Object ProviderName -match 'NET Runtime|Application Error|Error Reporting' | ForEach-Object { $_.Message } } }
$q = At 7 5; Alive 'przed menu'; Right $q[0] $q[1]; Alive 'menu'; Shot 'menu-przed-uloz'; Keys '{UP}{UP}{UP}{UP}{UP}{UP}{RIGHT}'; Shot 'menu-uloz'; Alive 'układanie w menu'; $before = Cell 'usun mnie.pdf' 9 6; Keys '{ENTER}'; Start-Sleep 2; Shot 'ulozone-wedlug-nazwy'; Alive 'po ułożeniu'; Check ((Cell 'usun mnie.pdf' 9 6) -ne $before) 'ikony ułożone według nazwy'
Stop-Process -Id $p.Id -ErrorAction SilentlyContinue; Start-Sleep 2; Set-ItemProperty 'HKCU:\Software\Paker\Menedzer' Theme 'light'; Launch; Keys '2580{ENTER}'; Start-Sleep 1; Keys '{F11}'; Start-Sleep 2; Shot 'jasny-motyw'
Check ((Get-Content (Join-Path $cfg 'pulpit.json') -Raw | ConvertFrom-Json).Wallpaper -eq 'paker') 'dawna tapeta Noc przeszła na Paker'
if ($script:bad) { exit 1 }
