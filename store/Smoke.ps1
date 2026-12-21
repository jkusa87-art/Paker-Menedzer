# Run only on a fresh Windows CI worker. Capture just the test application's client area.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Requires hosted Windows runner' }
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class StoreSmoke {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd,int cmd);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hwnd,int x,int y,int w,int h,bool repaint);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd,out Rect r);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int x,y,w,h; }
}
'@
$dir = Join-Path $env:RUNNER_TEMP 'manager-test'
[IO.Compression.ZipFile]::ExtractToDirectory((Get-Item out\*.msix).FullName,$dir)
$key = 'HKCU:\Software\Paker\Menedzer'
New-Item $key -Force | Out-Null
foreach ($lang in 'pl','en') {
    Set-ItemProperty $key Language $lang
    $app = Start-Process "$dir\Manager\PakerMenedzer.exe" -PassThru
    try {
        if (!$app.WaitForInputIdle(30000)) { throw 'No message loop' }
        Start-Sleep 3
        $app.Refresh()
        $hwnd = $app.MainWindowHandle
        if (!$hwnd) { throw 'No window' }
        [void][StoreSmoke]::ShowWindow($hwnd,9)
        if (![StoreSmoke]::MoveWindow($hwnd,0,0,1620,950,$true)) { throw 'Resize failed' }
        Start-Sleep 14
        $app.Refresh()
        if ($app.HasExited -or !$app.Responding -or $app.MainWindowTitle -notmatch 'Paker') { throw 'Manager not responding' }
        $r = New-Object StoreSmoke+Rect
        if (![StoreSmoke]::GetClientRect($hwnd,[ref]$r)) { throw 'Window not available' }
        $bmp = [Drawing.Bitmap]::new($r.w,$r.h)
        $g = [Drawing.Graphics]::FromImage($bmp)
        $dc = $g.GetHdc()
        try { if (![StoreSmoke]::PrintWindow($hwnd,$dc,3)) { throw 'Capture failed' } }
        finally { $g.ReleaseHdc($dc); $g.Dispose() }
        $bmp.Save("$PWD\out\manager-$lang.png",[Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
    } finally { if (!$app.HasExited) { $app.CloseMainWindow(); if (!$app.WaitForExit(5000)) { $app.Kill() } } }
}
