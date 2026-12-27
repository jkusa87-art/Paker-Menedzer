$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path "$stage\Assets" | Out-Null
$project = 'PakerMenedzer\PakerMenedzer.csproj'
$source = "$stage-src"
python "$PSScriptRoot\stage.py" $source
if ($LASTEXITCODE -ne 0) { throw 'Store resource staging failed' }
$project = Join-Path $source $project
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version
[xml]$manifest = Get-Content "$PSScriptRoot\AppxManifest.xml" -Raw -Encoding utf8
$manifest.Package.Identity.Version = "$version.0"
$manifest.Save("$stage\AppxManifest.xml")
dotnet publish $project -p:RuntimeFrameworkVersion=10.0.16 -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:EnableCompressionInSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -p:DefineConstants=PAKER_STORE -p:DebugType=None -o "$stage\Manager"
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
# Preserve original application licence and source provenance in this review package.
Copy-Item -LiteralPath 'LICENSE.txt','PRIVACY.md' -Destination "$stage\Manager"
if (!$env:GITHUB_SHA -or $env:GITHUB_SHA -notmatch '^[a-f0-9]{40}
$icon = [Drawing.Icon]::new((Resolve-Path 'PakerMenedzer\menedzer.ico').Path,256,256)
$original = $icon.ToBitmap()
foreach ($size in 44,50,150) {
    $bmp = [Drawing.Bitmap]::new($original,$size,$size)
    $bmp.Save("$stage\Assets\Logo$size.png",[Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
$original.Dispose()
$icon.Dispose()
$tool = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin\*\x64\makeappx.exe' | Sort-Object FullName -Descending | Select-Object -First 1
if (!$tool) { throw 'Install Windows SDK' }
New-Item -ItemType Directory -Force out | Out-Null
$file = "out\PakerManager-$version-x64.msix"
& $tool.FullName pack /o /d $stage /p $file
if ($LASTEXITCODE -ne 0) { throw 'MSIX validation failed' }
Get-FileHash $file
) { throw 'Exact source commit required' }
@("Source: https://github.com/jkusa87-art/Paker-Menedzer/tree/$env:GITHUB_SHA",
  "Source archive: https://github.com/jkusa87-art/Paker-Menedzer/archive/$env:GITHUB_SHA.zip",
  "Application licence: GPL v3 (see LICENSE.txt).",
  "Review build only: runtime redistribution terms and all notices require final clearance.") | Set-Content "$stage\Manager\CORRESPONDING-SOURCE.txt" -Encoding utf8
$dep = Get-Content "$stage\Manager\PakerMenedzer.deps.json" -Raw | ConvertFrom-Json
$packNames = @($dep.libraries.PSObject.Properties.Name | Where-Object { $_ -like 'runtimepack.*' })
foreach ($expected in 'runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.16','runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64/10.0.16') {
    if ($packNames -notcontains $expected) { throw "Unexpected runtime: $expected" }
}
if (@($packNames | Where-Object { $_ -notlike '*/10.0.16' }).Count) { throw 'Unexpected additional runtime version' }
$runtimeDocs = Join-Path $stage 'Manager\licenses'
$nugetRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }
$missing = @()
foreach ($pack in 'Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64','Microsoft.NETCore.App.Host.win-x64') {
    $dir = Join-Path $nugetRoot ($pack.ToLowerInvariant()+'\10.0.16')
    if (!(Test-Path $dir)) { $dir = Join-Path $env:DOTNET_ROOT ('packs\'+$pack+'\10.0.16') }
    $dst = Join-Path $runtimeDocs $pack
    New-Item -ItemType Directory -Force $dst | Out-Null
    foreach ($name in 'LICENSE.TXT','THIRD-PARTY-NOTICES.TXT') {
        $matches = @()
        if (Test-Path $dir -PathType Container) {
            $matches = @(Get-ChildItem -LiteralPath $dir -File -Recurse | Where-Object { $_.Name -ieq $name })
        }
        if ($matches.Count -eq 1 -and $matches[0].Length -gt 100) {
            Copy-Item -LiteralPath $matches[0].FullName -Destination (Join-Path $dst $name)
        } else { $missing += "$pack/$name" }
    }
}
@{licenceClearance=$false; sourceCommit=$env:GITHUB_SHA; runtimePacks=$packNames; missingRuntimeDocuments=$missing} | ConvertTo-Json -Depth 4 | Set-Content "$stage\Manager\STORE-REVIEW.json" -Encoding utf8
Add-Type -AssemblyName System.Drawing
$icon = [Drawing.Icon]::new((Resolve-Path 'PakerMenedzer\menedzer.ico').Path,256,256)
$original = $icon.ToBitmap()
foreach ($size in 44,50,150) {
    $bmp = [Drawing.Bitmap]::new($original,$size,$size)
    $bmp.Save("$stage\Assets\Logo$size.png",[Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
$original.Dispose()
$icon.Dispose()
$tool = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin\*\x64\makeappx.exe' | Sort-Object FullName -Descending | Select-Object -First 1
if (!$tool) { throw 'Install Windows SDK' }
New-Item -ItemType Directory -Force out | Out-Null
$file = "out\PakerManager-$version-x64.msix"
& $tool.FullName pack /o /d $stage /p $file
if ($LASTEXITCODE -ne 0) { throw 'MSIX validation failed' }
Get-FileHash $file
