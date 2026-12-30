$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path "$stage\Assets" | Out-Null
$project = 'PakerMenedzer\PakerMenedzer.csproj'
$source = "$stage-src"
python "$PSScriptRoot\stage.py" $source
if ($LASTEXITCODE -ne 0) { throw 'Store resource staging failed' }
$project = Join-Path $source $project
$projectXml = [xml](Get-Content $project -Raw)
$versionNodes = @($projectXml.SelectNodes('/Project/PropertyGroup/Version'))
if ($versionNodes.Count -ne 1) { throw 'Expected exactly one project version' }
$version = $versionNodes[0].InnerText.Trim()
if ($version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)
[xml]$manifest = Get-Content "$PSScriptRoot\AppxManifest.xml" -Raw -Encoding utf8
$manifest.Package.Identity.Version = "$version.0"
$manifest.Save("$stage\AppxManifest.xml")
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:EnableCompressionInSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -p:DefineConstants=PAKER_STORE -p:DebugType=None -o "$stage\Manager"
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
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
 -or ($version.Split('.') | Where-Object { [long]$_ -gt 65535 })) { throw 'Invalid MSIX project version' }
[xml]$manifest = Get-Content "$PSScriptRoot\AppxManifest.xml" -Raw -Encoding utf8
$manifest.Package.Identity.Version = "$version.0"
$manifest.Save("$stage\AppxManifest.xml")
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:EnableCompressionInSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -p:DefineConstants=PAKER_STORE -p:DebugType=None -o "$stage\Manager"
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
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
