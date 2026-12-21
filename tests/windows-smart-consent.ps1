# Only the published Manager is installed, never a catalogue app.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_OS -ne 'Windows' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Disposable hosted Windows CI only' }
$install = Join-Path $env:LOCALAPPDATA 'Programs\Paker Menedzer'
$exe = Join-Path $install 'PakerMenedzer.exe'
$reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PakerMenedzer'
$prefs = 'HKCU:\Software\Paker\Menedzer'
$usage = Join-Path $env:LOCALAPPDATA 'Paker\Menedzer\smart-usage-v1.json'
foreach ($existing in @($reg,$prefs,$install,(Split-Path $usage))) {
    if (Test-Path -LiteralPath $existing) { throw 'Clean test VM required' }
}
$base = 'https://github.com/jkusa87-art/Paker-Menedzer/releases/download/v1.3.13-preview.1/'
$name = 'PakerMenedzer-Setup-1.3.13.exe'
$setup = Join-Path $env:RUNNER_TEMP $name
$sums = Join-Path $env:RUNNER_TEMP 'SHA256SUMS.txt'
$sha = 'daa990966054707f4ad61e22efa166c2fefae332d0980b07d482c287ddec3bc5'
Invoke-WebRequest -UseBasicParsing -Uri ($base+'SHA256SUMS.txt') -OutFile $sums
if ((Get-FileHash $sums -Algorithm SHA256).Hash -ne '3d692168dabdcc7d8289ff5148dd1ec1f350db23c045c6f9683794edcf7696b6') { throw 'Checksum file changed' }
if ((Get-Content $sums -Raw).Trim() -ne "$sha  $name") { throw 'Published checksum disagrees' }
& curl.exe --fail --silent --show-error --location --proto '=https' --proto-redir '=https' --max-time 60 --output $setup ($base+$name)
if ($LASTEXITCODE -ne 0) { throw 'Preview download failed' }
if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne $sha) { throw 'Installer changed' }
Write-Host 'PASS: public preview installer and SHA256SUMS hashes agree'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase
$assemblies = @([System.Windows.Automation.AutomationElement].Assembly.Location,[System.Windows.Automation.ControlType].Assembly.Location,[System.Windows.Rect].Assembly.Location,'System.dll','System.Core.dll')
Add-Type -ReferencedAssemblies $assemblies -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
public static class ConsentProbe {
    delegate bool Callback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback, IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr hwnd,int id);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,Callback callback,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr w,int msg,IntPtr len,StringBuilder text,int flags,int timeout,out IntPtr result);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr w,ref Point p);
    struct Point {public int x,y;}
    static int processId;
    static IntPtr main;
    static bool Ours(IntPtr hwnd) {
        int p; GetWindowThreadProcessId(hwnd,out p);
        return p==processId && IsWindowVisible(hwnd);
    }
    static string Title(IntPtr hwnd) {
        var b=new StringBuilder(160); GetWindowText(hwnd,b,b.Capacity);return b.ToString();
    }
    static bool IsDialog(IntPtr window) {
        var b=new StringBuilder(100);GetClassName(window,b,b.Capacity);return b.ToString()=="#32770";
    }
    static List<IntPtr> Windows() {
        var list=new List<IntPtr>();
        EnumWindows(delegate(IntPtr h,IntPtr l){if(Ours(h))list.Add(h);return true;},IntPtr.Zero);
        return list;
    }
    static void Wait(string step,Func<bool> predicate,int seconds=15) {
        var clock=Stopwatch.StartNew();
        do {
            try { if(predicate())return; } catch(ElementNotAvailableException) {}
            Thread.Sleep(180);
        }while(clock.Elapsed.TotalSeconds<seconds);
        throw new Exception("Timeout at "+step+"; target window count "+Windows().Count);
    }
    static IntPtr Window(string title,bool message=false,int timeout=15) {
        IntPtr found=IntPtr.Zero;
        Wait(title,delegate {
            foreach(var h in Windows())if(Title(h)==title && IsDialog(h)==message){found=h;return true;}
            return false;
        },timeout);
        return found;
    }
    static AutomationElement Find(IntPtr hwnd,string label) {
        var item=AutomationElement.FromHandle(hwnd).FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty,label));
        if(item!=null && item.Current.ProcessId==processId && item.Current.IsEnabled) return item;
        return null;
    }
    static AutomationElement Control(IntPtr window,string label,int seconds=15) {
        AutomationElement e=null;
        Wait(label,()=> (e=Find(window,label))!=null,seconds);
        return e;
    }
    static void Post(IntPtr hwnd,int code,int key=0) {
        if(!Ours(hwnd)||!IsWindowEnabled(hwnd)||!PostMessage(hwnd,code,(IntPtr)key,IntPtr.Zero))
            throw new Exception("Refusing unavailable or foreign target");
    }
    static void Invoke(AutomationElement el) {
        if(el.Current.ProcessId!=processId || !el.Current.IsEnabled)throw new Exception("Unexpected action target");
        IntPtr handle=(IntPtr)el.Current.NativeWindowHandle;
        if(handle!=IntPtr.Zero && Ours(handle)){Post(handle,0xf5);return;}
        var action=(InvokePattern)el.GetCurrentPattern(InvokePattern.Pattern);
        // Modal actions may not return until their dialog has closed.
        Task.Run(()=>action.Invoke());
    }
    static void Menu(string label) {
        Console.WriteLine("Opening Settings > "+label);
        var button=Control(main,"Settings");
        var gear=(IntPtr)button.Current.NativeWindowHandle;
        Post(gear,0x100,32); Post(gear,0x101,32);
        Thread.Sleep(350);
        IntPtr menu=IntPtr.Zero;
        AutomationElement item=null;
        Wait("Settings > "+label,delegate {
            foreach(var w in Windows()){
                if(w==main)continue;
                var cls=new StringBuilder(160);GetClassName(w,cls,cls.Capacity);
                if(!cls.ToString().StartsWith("WindowsForms10."))continue;
                menu=w;
                item=Find(w,label);
                if(item!=null && item.Current.ControlType==ControlType.MenuItem)return true;
            }
            return false;
        });
        Console.WriteLine("Located "+label);
        var rect=item.Current.BoundingRectangle;
        var point=new Point{x=(int)(rect.Left+rect.Width/2),y=(int)(rect.Top+rect.Height/2)};
        if(rect.IsEmpty || !ScreenToClient(menu,ref point)||!Ours(menu))throw new Exception("Invalid menu target");
        var coords=(IntPtr)((point.y<<16)|point.x);
        if(!PostMessage(menu,0x200,IntPtr.Zero,coords) || !PostMessage(menu,0x201,(IntPtr)1,coords) || !PostMessage(menu,0x202,IntPtr.Zero,coords))throw new Exception("Menu click failed");
    }
    static void Consent(string caption,string prefix,bool accept) {
        var box=Window(caption,true);
        var yes=GetDlgItem(box,6);var no=GetDlgItem(box,7);
        Wait("Yes/No, default No",()=>Ours(yes)&&Ours(no)&&(GetWindowLong(no,-16)&15)==1);
        bool described=false;
        EnumChildWindows(box,delegate(IntPtr h,IntPtr l){
            var b=new StringBuilder(600);IntPtr result;
            if(Ours(h)) SendMessageTimeout(h,13,(IntPtr)b.Capacity,b,2,1000,out result);
            if(b.ToString().StartsWith(prefix,StringComparison.Ordinal))described=true;
            return true;
        },IntPtr.Zero);
        if(!described)throw new Exception("Unexpected consent text in "+caption);
        Post(accept?yes:no,0xf5);
        Wait("close consent",()=>!Ours(box));
    }
    static void CheckInactive() {
        Wait("inactive indicator",()=>Title(main)=="Paker App Manager");
    }
    static void CloseModal(IntPtr h) {
        Post(h,0x10);Wait("return to Manager",()=>!Ours(h)&&IsWindowEnabled(main));
    }
    public static void Run(int pid) {
        processId=pid;
        main=Window("Paker App Manager",false,40);
        Control(main,"Refresh",70);
        Console.WriteLine("PASS: Manager ready, no active usage in title");
        Menu("Smart Scan");
        Consent("Paker Smart Scan","Analyze installed programs",false);
        Wait("scan refusal returns to Manager",()=>IsWindowEnabled(main));
        Thread.Sleep(500);
        foreach(var h in Windows())if(Title(h)=="Paker Smart Scan")throw new Exception("Profiles shown after refusal");
        Console.WriteLine("PASS: Smart Scan defaults to No; refusal leaves no profile dialog");
        Menu("Smart Scan");
        Consent("Paker Smart Scan","Analyze installed programs",true);
        var profiles=Window("Paker Smart Scan");
        Control(profiles,"Show recommendations");
        var remember=Control(profiles,"Remember only selected profiles on this device");
        var toggle=(TogglePattern)remember.GetCurrentPattern(TogglePattern.Pattern);
        if(toggle.Current.ToggleState!=ToggleState.Off)throw new Exception("Profile persistence enabled by default");
        CloseModal(profiles);
        Console.WriteLine("PASS: Smart Scan consent opens editable profile review; no default persistence, cancelled before recommendation or install");
        Menu("Smart Usage");
        var usage=Window("Smart Usage");
        Invoke(Control(usage,"Start measurement"));
        Consent("Smart Usage","Enable measurement until",false);
        Control(usage,"Start measurement");CheckInactive();
        Console.WriteLine("PASS: Smart Usage defaults to No; refusal retains inactive state");
        Invoke(Control(usage,"Start measurement"));
        Consent("Smart Usage","Enable measurement until",true);
        Control(usage,"Stop measurement");
        Wait("active caption",()=>Title(main).Contains("Usage active"));
        Thread.Sleep(5400);
        CloseModal(usage);
        var indicator=Control(main,"Usage active "+(char)0x2014+" stop");
        Console.WriteLine("PASS: opt-in starts measurement and shows visible stop action");
        Invoke(indicator);CheckInactive();
        Menu("Smart Usage");
        usage=Window("Smart Usage");
        Control(usage,"Start measurement");
        CloseModal(usage);
        Console.WriteLine("PASS: stop ends measurement; reopening does not start it again");
        Post(main,0x10);
    }
}
'@
$installer = Start-Process -FilePath $setup -ArgumentList '/S' -Wait -PassThru
if ($installer.ExitCode -ne 0) { throw 'NSIS installation failed' }
$entry = Get-ItemProperty -LiteralPath $reg
if ($entry.DisplayVersion -ne '1.3.13' -or $entry.InstallLocation -ne $install -or !(Test-Path $exe -PathType Leaf)) { throw 'Unexpected installation' }
New-ItemProperty -Path $prefs -Name AutoUpdate -Value 0 -PropertyType DWord -Force | Out-Null
New-ItemProperty -Path $prefs -Name Language -Value 'en' -PropertyType String -Force | Out-Null
$proc = Start-Process -FilePath $exe -ArgumentList '--updated' -PassThru
try {
    try { [ConsentProbe]::Run($proc.Id) } catch { Write-Host $_.Exception.InnerException.StackTrace; throw }
    if (!$proc.WaitForExit(15000) -or $proc.ExitCode -ne 0) { throw 'Manager failed to exit cleanly' }
    $values = Get-ItemProperty $prefs
    if ($values.SmartProfiles -or $values.SmartHiddenApps -or $values.AutoUpdate -ne 0) { throw 'Unexpected stored preferences' }
    if ((Test-Path $usage) -or (Test-Path "$usage.tmp")) { throw 'Unexpected usage data for an unrecognized foreground tool' }
    Write-Host 'PASS: no saved profile, hidden IDs, usage history or automatic updates'
} finally {
    if (!$proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
    $remove = Start-Process -FilePath (Join-Path $install 'Odinstaluj.exe') -ArgumentList '/S' -Wait -PassThru
    if ($remove.ExitCode -ne 0 -or (Test-Path $reg) -or (Test-Path $exe)) { throw 'Cleanup failed' }
}
