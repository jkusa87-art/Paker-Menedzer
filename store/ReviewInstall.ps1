# Review only on a fresh disposable runner. The original MSIX remains unsigned for Store review.
$ErrorActionPreference='Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Requires hosted Windows runner' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$p = @(Get-ChildItem out -File -Filter '*.msix')
if ($p.Count -ne 1 -or $p[0].Name -ne 'PakerManager-1.2.60-x64.msix') { throw 'Wrong exact version' }
$original = $p[0].FullName
$hash = (Get-FileHash $original -Algorithm SHA256).Hash
$z = [IO.Compression.ZipFile]::OpenRead($original)
function Read-Entry($name) {
    $e = $z.GetEntry($name)
    if (!$e) { throw "Missing $name" }
    $sr = New-Object IO.StreamReader($e.Open())
    try { return $sr.ReadToEnd() } finally { $sr.Dispose() }
}
try {
    [xml]$m = Read-Entry 'AppxManifest.xml'
    $id = $m.Package.Identity
    if ($id.Name -ne 'JacekKusa.MenederaplikacjiPaker' -or $id.Publisher -ne 'CN=40E89852-A1EC-4C78-9613-D5CF88CF9602' -or $id.Version -ne '1.2.60.0' -or $id.ProcessorArchitecture -ne 'x64' -or $m.Package.Properties.PublisherDisplayName -ne 'PakerSoft.com') { throw 'Store identity differs' }
    if ($z.GetEntry('AppxSignature.p7x')) { throw 'Unexpected production signature' }
    if (!(Read-Entry 'Manager/LICENSE.txt') -or !(Read-Entry 'Manager/PRIVACY.md')) { throw 'Missing original application documents' }
    if ((Read-Entry 'Manager/CORRESPONDING-SOURCE.txt') -notmatch [regex]::Escape($env:GITHUB_SHA)) { throw 'Source commit not recorded' }
    $review = Read-Entry 'Manager/STORE-REVIEW.json' | ConvertFrom-Json
    if ($review.licenceClearance -ne $false -or $review.sourceCommit -ne $env:GITHUB_SHA) { throw 'Review metadata mismatch' }
    $deps = Read-Entry 'Manager/PakerMenedzer.deps.json' | ConvertFrom-Json
    $runtime = @($deps.libraries.PSObject.Properties.Name | Where-Object { $_ -like 'runtimepack.*' })
    foreach ($name in 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.16','runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64/10.0.16') {
        if ($runtime -notcontains $name) { throw "Missing exact runtime $name" }
    }
    if (@($runtime | Where-Object { $_ -notlike '*/10.0.16' }).Count) { throw 'Unexpected runtime' }
    $stream=$z.GetEntry('Manager/PakerMenedzer.exe').Open()
    try { $sha=[Security.Cryptography.SHA256]::Create(); try { $exeHash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') } finally { $sha.Dispose() } } finally { $stream.Dispose() }
} finally { $z.Dispose() }
$dir=Join-Path $env:RUNNER_TEMP 'manager-install-review'
New-Item -ItemType Directory -Force $dir | Out-Null
$copy=Join-Path $dir 'manager-test.msix'
Copy-Item $original $copy
$sign=Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin\*\x64\signtool.exe' | Sort-Object FullName -Descending | Select-Object -First 1
if (!$sign) { throw 'SignTool missing' }
$cert=$null; $pkg=$null; $proc=$null
try {
    if (Get-AppxPackage -Name $id.Name) { throw 'Existing package on review runner' }
    $cert=New-SelfSignedCertificate -Type CodeSigningCert -Subject $id.Publisher -CertStoreLocation 'Cert:\CurrentUser\My' -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -NotAfter (Get-Date).AddDays(1)
    $cer=Join-Path $dir 'test-only.cer'
    Export-Certificate -Cert $cert -FilePath $cer | Out-Null
    Import-Certificate -FilePath $cer -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
    & $sign.FullName sign /fd SHA256 /sha1 $cert.Thumbprint $copy
    if ($LASTEXITCODE -ne 0) { throw 'Temporary signing failed' }
    & $sign.FullName verify /pa $copy
    if ($LASTEXITCODE -ne 0) { throw 'Temporary signature verification failed' }
    Add-AppxPackage -Path $copy -ErrorAction Stop
    $pkg=Get-AppxPackage -Name $id.Name
    if (!$pkg -or [string]$pkg.Version -ne '1.2.60.0' -or $pkg.Status -ne 'Ok') { throw 'Installed identity mismatch' }
    $exe=Join-Path $pkg.InstallLocation 'Manager\PakerMenedzer.exe'
    if ((Get-FileHash $exe -Algorithm SHA256).Hash -ne $exeHash) { throw 'Installed executable differs' }
    Add-Type @'
using System;
using System.Runtime.InteropServices;
[ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IActivation { uint ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string app, [MarshalAs(UnmanagedType.LPWStr)] string args, uint options, out uint pid); }
[ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")] class ActivationManager {}
public static class ManagerActivate { public static uint Launch(string id) { var a=(IActivation)new ActivationManager(); uint pid; uint hr=a.ActivateApplication(id,null,0,out pid); if(hr!=0) Marshal.ThrowExceptionForHR((int)hr); return pid; } }
'@
    $pid2=[ManagerActivate]::Launch($pkg.PackageFamilyName+'!PakerManager')
    if (!$pid2) { throw 'No activated PID' }
    $proc=Get-Process -Id $pid2
    $visible=$false
    for ($i=0; $i -lt 45; $i++) {
        $proc.Refresh()
        if ($proc.HasExited) { throw 'Application exited' }
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { $visible=$true; break }
        Start-Sleep 1
    }
    if (!$visible -or $proc.Path -ne $exe -or $proc.MainWindowTitle -notmatch 'Paker') { throw 'Registered activation not verified' }
    @{licenceClearance=$false; sourceCommit=$env:GITHUB_SHA; packageSha256=$hash; runtime=$runtime; missingRuntimeDocuments=@($review.missingRuntimeDocuments); installAndActivation=$true; listingLocales=@($m.Package.Resources.Resource.Language); note='Review only. No Microsoft certification. Screenshots require separate visual validation; IARC, Store-channel functional behaviour and distribution terms remain open.'} | ConvertTo-Json -Depth 5 | Set-Content out/store-review.json -Encoding UTF8
} finally {
    if ($proc -and !$proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
    if ($pkg) { Remove-AppxPackage -Package $pkg.PackageFullName -ErrorAction Stop }
    if ($cert) {
        Remove-Item -LiteralPath ('Cert:\LocalMachine\TrustedPeople\'+$cert.Thumbprint) -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath ('Cert:\CurrentUser\My\'+$cert.Thumbprint) -ErrorAction SilentlyContinue
    }
    if ((Get-FileHash $original -Algorithm SHA256).Hash -ne $hash) { throw 'Original package changed' }
}
