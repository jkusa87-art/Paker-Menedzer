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
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:EnableCompressionInSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=false -p:DefineConstants=PAKER_STORE -p:DebugType=None -o "$stage\Manager"
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
# Retain exact application and source notices in the Store payload; audit remains separate.
Copy-Item 'LICENSE.txt','PRIVACY.md' -Destination "$stage\Manager"
@('Corresponding source for this candidate:',"https://github.com/jkusa87-art/Paker-Menedzer/tree/$env:GITHUB_SHA","https://github.com/jkusa87-art/Paker-Menedzer/archive/$env:GITHUB_SHA.zip",'Store staging procedure: store/stage.py and store/Build.ps1 in the linked source.') | Set-Content -Encoding UTF8 "$stage\Manager\CORRESPONDING-SOURCE.txt"
$runtimeConfig=Get-Content "$stage\Manager\PakerMenedzer.runtimeconfig.json" -Raw | ConvertFrom-Json
$frameworks=@($runtimeConfig.runtimeOptions.includedFrameworks)
if ($frameworks.Count -eq 0 -or @($frameworks|Where-Object {$_.version -notmatch '^10\.'}).Count -ne 0) { throw 'Expected .NET 10 self-contained runtime' }
$nugetRoot=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $env:USERPROFILE '.nuget\packages'}
$licenseDir=Join-Path "$stage\Manager" 'Runtime-Licenses'
New-Item -ItemType Directory -Force $licenseDir|Out-Null
foreach($fx in $frameworks){
  $packName=switch($fx.name){'Microsoft.NETCore.App'{'microsoft.netcore.app.runtime.win-x64'} 'Microsoft.WindowsDesktop.App'{'microsoft.windowsdesktop.app.runtime.win-x64'} default{throw "Unknown runtime framework: $($fx.name)"}}
  $pack=Join-Path (Join-Path $nugetRoot $packName) $fx.version
  $docs=@(Get-ChildItem -LiteralPath $pack -File|Where-Object {$_.Name -match '^(LICENSE|THIRD.?PARTY.?NOTICES)(\..*)?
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
})
  if(-not($docs|Where-Object {$_.Name -match '^LICENSE'}) -or -not($docs|Where-Object {$_.Name -match '^THIRD'})){throw "Runtime licence or notices missing: $packName $($fx.version)"}
  foreach($doc in $docs){Copy-Item -LiteralPath $doc.FullName -Destination (Join-Path $licenseDir "$packName-$($fx.version)-$($doc.Name)")}
}
$frameworks | ConvertTo-Json | Set-Content -Encoding UTF8 "$stage\Manager\Runtime-Licenses\frameworks.json"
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
