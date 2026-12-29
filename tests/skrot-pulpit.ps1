# Menedżer: skrót na pulpicie powstaje przy pierwszej instalacji, a aktualizacja nie przywraca usuniętego. Tylko na maszynie testowej.
param([Parameter(Mandatory = $true)][string]$Setup)
$ErrorActionPreference = 'Stop'; $Setup = (Resolve-Path $Setup).Path
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PakerMenedzer'; $desk = [Environment]::GetFolderPath('DesktopDirectory')
function Install { $p = Start-Process $Setup -ArgumentList '/S' -Wait -PassThru; if ($p.ExitCode) { throw "instalator: $($p.ExitCode)" } }
function Links { $s = New-Object -ComObject WScript.Shell; @(Get-ChildItem $desk -Filter *.lnk | Where-Object { $s.CreateShortcut($_.FullName).TargetPath -like '*\PakerMenedzer.exe' }) }
if (Test-Path $key) { Get-Process PakerMenedzer -ErrorAction SilentlyContinue | Stop-Process -Force; $u = (Get-ItemProperty $key).UninstallString.Trim('"'); Start-Process $u -ArgumentList '/S' -Wait; for ($i = 0; $i -lt 40 -and (Test-Path $key); $i++) { Start-Sleep -Milliseconds 500 } }
if ((Links).Count) { throw 'odinstalowanie zostawiło skrót' }
Install; if ((Links).Count -ne 1) { throw "pierwsza instalacja: skrótów $((Links).Count)" }
Install; if ((Links).Count -ne 1) { throw "aktualizacja ze skrótem: $((Links).Count)" }
Links | Remove-Item; Install; if ((Links).Count) { throw 'aktualizacja przywróciła usunięty skrót' }
Write-Host 'PASS: skrót tylko przy pierwszej instalacji'
