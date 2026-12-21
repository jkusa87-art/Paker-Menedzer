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
$old = Get-Pinned 'https://github.com/jkusa87-art/Paker-Menedzer/releases/download/v1.2.25/PakerMenedzer-Setup-1.2.25.exe' '652a2f0066f693660dbe4d516419a82846e3b299638230df985f3f5bb31cff02' 'old.exe'
$new = Get-Pinned 'https://github.com/jkusa87-art/Paker-Menedzer/releases/download/v1.3.12-preview.1/PakerMenedzer-Setup-1.3.12.exe' '0b27ff5028b2ca041492a7da54b7a2a58f1654504a5771aa073009180c0548fe' 'new.exe'
Install-And-Check $old '1.2.25'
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
Install-And-Check $new '1.3.12'
Check-Settings
# Seed only synthetic preference IDs on the disposable VM to test upgrade retention.
New-ItemProperty -Path $settings -Name SmartProfiles -Value 'office;video' -PropertyType String -Force | Out-Null
New-ItemProperty -Path $settings -Name SmartHiddenApps -Value 'pdf-editor;photo' -PropertyType String -Force | Out-Null
New-ItemProperty -Path $settings -Name Language -Value 'en' -PropertyType String -Force | Out-Null
$usage = Join-Path $dataPath 'smart-usage-v1.json'
$day = (Get-Date).ToUniversalTime().ToString('yyyy-MM-dd')
ConvertTo-Json -Compress -InputObject @(@{Day=$day;Capability='documents';Seconds=60;Samples=12}) | Set-Content -LiteralPath $usage -Encoding utf8NoBOM
$candidate = (Resolve-Path 'installer/PakerMenedzer-Setup-1.3.13.exe').Path
function Check-IntelligencePreferences {
    Check-Settings
    $value = Get-ItemProperty -Path $settings
    if ($value.SmartProfiles -ne 'office;video' -or $value.SmartHiddenApps -ne 'pdf-editor;photo' -or $value.Language -ne 'en') { throw 'Intelligence preferences lost' }
    $history = @(Get-Content -LiteralPath $usage -Raw | ConvertFrom-Json)
    if ($history.Count -ne 1 -or $history[0].Capability -ne 'documents' -or $history[0].Seconds -ne 60 -or $history[0].Samples -ne 12) { throw 'Synthetic usage aggregate lost or altered' }
    Write-Host 'PASS: explicit local profile, dismissed catalogue IDs and synthetic usage aggregate preserved'
}
Install-And-Check $candidate '1.3.13'
Check-IntelligencePreferences
# Simulate a missing registered EXE in the disposable VM; no user installation is touched.
$exe = Join-Path $appPath 'PakerMenedzer.exe'
Remove-Item -LiteralPath $exe
if (Test-Path -LiteralPath $exe) { throw 'Fixture EXE removal failed' }
Install-And-Check $candidate '1.3.13'
Check-IntelligencePreferences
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
Check-IntelligencePreferences
$un = Join-Path $appPath 'Odinstaluj.exe'
if (!(Test-Path -LiteralPath $un -PathType Leaf)) { throw 'Uninstaller missing' }
$p = Start-Process -FilePath $un -ArgumentList '/S' -PassThru -Wait
if ($p.ExitCode -ne 0) { throw "Uninstaller exit $($p.ExitCode)" }
if ((Test-Path $reg) -or (Test-Path $exe)) { throw 'Uninstall did not remove registry/exe' }
Write-Host 'PASS: uninstall removes registered installation'
if ((Get-Content -LiteralPath $marker -Raw).Trim() -ne 'paker-qa-sentinel') { throw 'Synthetic app data lost on uninstall' }
Write-Host 'PASS: synthetic app data marker retained on uninstall'
Write-Host 'PASS: verified stable to preview to release candidate upgrade and installer lifecycle'

