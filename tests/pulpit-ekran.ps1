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

# 1. pierwsze uruchomienie: pulpit zakłada się sam
Launch; Shot 'pierwszy-start'
Check (Test-Path (Join-Path $root 'office.pakerapp')) 'skróty na start'
Check (((Get-Item (Join-Path $root '.kosz') -Force).Attributes -band 2) -eq 2) 'ukryty kosz'
Stop-Process -Id $p.Id; Start-Sleep 2

# 2. znany układ ikon
@{ Root=$root; Wallpaper='noc'; Seeded=$true; Cells=@{ ':dokumenty'=@(0,0); ':dysk'=@(0,1); ':zdjecia'=@(0,2); ':kosz'=@(8,5); 'Faktury'=@(3,1); 'umowa.docx'=@(3,2); 'notatka.txt'=@(4,2); 'usun mnie.pdf'=@(5,2); 'zdjecie.png'=@(4,1) } } | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $cfg 'pulpit.json') -Encoding utf8NoBOM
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
Check ($j.'9x2' -and ($j.'9x2'.':kosz' -join ',') -ne ($j.'9x6'.':kosz' -join ',')) 'osobny układ dla małego okna'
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
Click 878 702; Shot 'menu-chmury'; Keys '{DOWN}{ENTER}'; Shot 'pytanie-o-dysk'; Keys '{ESC}'
Check (!(Test-Path (Join-Path $cfg 'pulpit-google.bin'))) 'bez zgody nic nie łączy'
Click 50 702; Shot 'menu-paker'; Keys '{ESC}{ESC}'; Shot 'pasek'; Keys '{F11}'; Shot 'zwykle-okno'
$p.Refresh(); Check (!$p.HasExited -and $p.MainWindowTitle -eq 'Menedżer aplikacji Paker') "program działa do końca ($($p.MainWindowTitle))"
Stop-Process -Id $p.Id -ErrorAction SilentlyContinue
if ($script:bad) { exit 1 }
