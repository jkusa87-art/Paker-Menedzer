$ErrorActionPreference = 'Stop'
$root = Join-Path $env:RUNNER_TEMP 'PakerReleaseSmoke'
New-Item -ItemType Directory -Path $root -Force | Out-Null
$reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PakerMenedzer'
$settings = 'HKCU:\Software\Paker\Menedzer'
$appPath = Join-Path $env:LOCALAPPDATA 'Programs\Paker Menedzer'
$dataPath = Join-Path $env:LOCALAPPDATA 'Paker\Menedzer'
if ((Test-Path $reg) -or (Test-Path $appPath) -or (Test-Path $settings)) { throw 'Refusing to run on a non-clean test VM' }
function Get-Pinned([string]$url,[string]$expected,[string]$name) {
    $out = Join-Path $root $name
    Invoke-WebRequest -Uri $url -OutFile $out
    $digest = (Get-FileHash -Path $out -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($digest -ne $expected) { throw "SHA256 mismatch: $name" }
    Write-Host "PASS: published asset digest $name"
    return $out
}
function Install-And-Check([string]$path,[string]$version) {
    $p = Start-Process -FilePath $path -ArgumentList '/S' -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "Installer exit $($p.ExitCode)" }
    $entry = Get-ItemProperty -Path $reg
    if ($entry.DisplayVersion -ne $version) { throw "Registered version incorrect: $($entry.DisplayVersion)" }
    if ($entry.InstallLocation -ne $appPath) { throw "Unexpected installation path: $($entry.InstallLocation)" }
    $exe = Join-Path $appPath 'PakerMenedzer.exe'
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Installed EXE missing' }
    $product = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
    if (!($product -match ('^'+[regex]::Escape($version)+'([.+-]|$)'))) { throw "Incorrect executable product version: $product" }
    Write-Host "PASS: installed and registered $version, binary version $product"
}
$old = Get-Pinned 'https://github.com/jkusa87-art/Paker-Menedzer/releases/download/v1.2.18/PakerMenedzer-Setup-1.2.18.exe' '27206949ea23598eca96c501648bfee82240291155ad5b207416571054136068' 'old.exe'
$new = Get-Pinned 'https://github.com/jkusa87-art/Paker-Menedzer/releases/download/v1.3.7-preview.1/PakerMenedzer-Setup-1.3.7.exe' '5a09486a03220a9067713f3cde3931fb51f48d004a2f018559fce2d53eb1dcac' 'new.exe'
Install-And-Check $old '1.2.18'
New-Item -Path $settings -Force | Out-Null
New-ItemProperty -Path $settings -Name AutoUpdate -Value 0 -PropertyType DWord -Force | Out-Null
New-ItemProperty -Path $settings -Name Theme -Value 'dark' -PropertyType String -Force | Out-Null
New-Item -ItemType Directory -Path $dataPath -Force | Out-Null
$marker = Join-Path $dataPath 'QA-data-marker.txt'
Set-Content -LiteralPath $marker -Value 'paker-qa-sentinel'
function Check-Settings {
    $value = Get-ItemProperty -Path $settings
    if ($value.AutoUpdate -ne 0 -or $value.Theme -ne 'dark') { throw 'Settings lost' }
    if ((Get-Content -LiteralPath $marker -Raw).Trim() -ne 'paker-qa-sentinel') { throw 'Data marker lost' }
    Write-Host 'PASS: existing settings and synthetic data preserved'
}
Install-And-Check $new '1.3.7'
Check-Settings
# Simulate a missing registered EXE in the disposable VM; no user installation is touched.
$exe = Join-Path $appPath 'PakerMenedzer.exe'
Remove-Item -LiteralPath $exe
if (Test-Path -LiteralPath $exe) { throw 'Fixture EXE removal failed' }
Install-And-Check $new '1.3.7'
Check-Settings
# Skip self-update for this exact-release launch test. App update flag is disabled in this VM.
$proc = Start-Process -FilePath $exe -ArgumentList '--updated' -PassThru
try {
    Start-Sleep -Seconds 15
    $proc.Refresh()
    if ($proc.HasExited) { throw "Application exited early: $($proc.ExitCode)" }
    Write-Host 'PASS: exact installed app process survives startup'
    if ($proc.MainWindowHandle -ne 0) { Write-Host 'PASS: native main window handle present' }
    else { Write-Host 'SKIP: desktop window handle unavailable in hosted session; no UI interaction claim' }
} finally {
    if (!$proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
}
$un = Join-Path $appPath 'Odinstaluj.exe'
if (!(Test-Path -LiteralPath $un -PathType Leaf)) { throw 'Uninstaller missing' }
$p = Start-Process -FilePath $un -ArgumentList '/S' -PassThru -Wait
if ($p.ExitCode -ne 0) { throw "Uninstaller exit $($p.ExitCode)" }
if ((Test-Path $reg) -or (Test-Path $exe)) { throw 'Uninstall did not remove registry/exe' }
Write-Host 'PASS: uninstall removes registered installation'
if ((Get-Content -LiteralPath $marker -Raw).Trim() -ne 'paker-qa-sentinel') { throw 'Synthetic app data lost on uninstall' }
Write-Host 'PASS: synthetic app data marker retained on uninstall'
Write-Host 'PASS: published installer lifecycle smoke test'
