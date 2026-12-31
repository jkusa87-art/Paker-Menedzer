# Zdjęcia listy programów na Windows: jasny i ciemny wygląd, programy i gry.
param([string]$Exe, [string]$Out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
New-Item -ItemType Directory -Force $Out | Out-Null
New-Item -Force 'HKCU:\Software\Paker\Menedzer' | Out-Null
Set-ItemProperty 'HKCU:\Software\Paker\Menedzer' Language 'pl'
function Shot($name) { $b = [Windows.Forms.SystemInformation]::VirtualScreen; $i = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0,0,0,0,$i.Size); $i.Save((Join-Path $Out "windows-$name.png")); $g.Dispose(); $i.Dispose() }
foreach ($t in 'light','dark') {
  Set-ItemProperty 'HKCU:\Software\Paker\Menedzer' Theme $t
  $p = Start-Process $Exe -PassThru; Start-Sleep 25; $p.Refresh()
  if ($p.HasExited -or $p.MainWindowHandle -eq 0) { throw 'program nie pokazał okna' }
  $w = [Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
  foreach ($tab in 'Biurowe','Gry') {
    $c = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), $tab
    $b = $w.FindFirst([Windows.Automation.TreeScope]::Descendants, $c); if (!$b) { throw "brak zakładki $tab" }
    $b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 6; Shot "$t-$tab"
  }
  Stop-Process -Id $p.Id -Force; Start-Sleep 2
}
# dolna belka podczas pobierania i instalowania oraz to samo okno przy skali ekranu 150%
Add-Type 'using System; using System.Runtime.InteropServices; public static class Skala { [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, int b, IntPtr c, uint d); }'
foreach ($scale in 0,2) {
  [Skala]::SystemParametersInfo(0x009F, $scale, [IntPtr]::Zero, 1) | Out-Null; Start-Sleep 3
  Set-ItemProperty 'HKCU:\Software\Paker\Menedzer' Theme 'light'
  $p = Start-Process $Exe -PassThru; Start-Sleep 25; $p.Refresh(); Shot "skala-$scale"
  $w = [Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
  $c = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), 'Zainstaluj'
  $b = $w.FindFirst([Windows.Automation.TreeScope]::Descendants, $c); if (!$b) { throw 'brak przycisku Zainstaluj' }
  $b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
  foreach ($i in 1..8) { Start-Sleep -Milliseconds 1200; Shot "skala-$scale-praca-$i" }
  Start-Sleep 20; Shot "skala-$scale-po"
  Stop-Process -Id $p.Id -Force; Start-Sleep 2
}
