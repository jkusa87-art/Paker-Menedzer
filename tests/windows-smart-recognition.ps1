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
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,Accessibility
$assemblies = @([System.Windows.Automation.AutomationElement].Assembly.Location,[System.Windows.Automation.ControlType].Assembly.Location,[System.Windows.Rect].Assembly.Location,[Accessibility.IAccessible].Assembly.Location,'System.dll','System.Core.dll')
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
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size,Tick; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder buffer,uint size,out uint needed);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr window,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible obj);
    static bool NormalInput() {
        IntPtr d=OpenInputDesktop(0,false,1);
        if(d==IntPtr.Zero)return false;
        try {
            var name=new StringBuilder(64);uint bytes;
            if(!GetUserObjectInformation(d,2,name,128,out bytes) || !String.Equals(name.ToString(),"Default",StringComparison.OrdinalIgnoreCase))return false;
        } finally {CloseDesktop(d);}
        var info=new LastInput{Size=(uint)Marshal.SizeOf(typeof(LastInput))};
        return Environment.UserInteractive && GetLastInputInfo(ref info) && unchecked((uint)Environment.TickCount-info.Tick)<=60000;
    }
    static bool HomeChecked(IntPtr profiles) {
        var list=AutomationElement.FromHandle(profiles).FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.List));
        if(list==null || list.Current.ProcessId!=processId)throw new Exception("Missing profiles list");
        var items=list.FindAll(TreeScope.Children,Condition.TrueCondition);
        foreach (AutomationElement child in items) {
            var name=child.Current.Name;
            object pattern;
            if(name.StartsWith("Home") && name.EndsWith("media") && child.TryGetCurrentPattern(TogglePattern.Pattern,out pattern))
                return ((TogglePattern)pattern).Current.ToggleState==ToggleState.On;
        }
        // Older accessibility providers expose only the MSAA checked state.
        var handle=(IntPtr)list.Current.NativeWindowHandle;
        var iid=typeof(Accessibility.IAccessible).GUID;Accessibility.IAccessible root;
        if(!Ours(handle)||AccessibleObjectFromWindow(handle,0xfffffffc,ref iid,out root)!=0)throw new Exception("Checked state inaccessible");
        for(int i=1;i<=root.accChildCount;i++) {
            var child=root.get_accChild(i) as Accessibility.IAccessible;
            var name=child!=null?child.get_accName(0):root.get_accName(i);
            if(name!=null && name.StartsWith("Home") && name.EndsWith("media")) {
                var state=child!=null?child.get_accState(0):root.get_accState(i);
                return (Convert.ToInt32(state)&16)!=0;
            }
        }
        throw new Exception("Home profile not available");
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    static bool ScanHome(bool usageExists) {
        // This is a separate, one-shot scan after measurement was stopped or skipped.
        // Return to the Manager to open its menu once 7-Zip has finished showing its window.
        SetForegroundWindow(main);
        Thread.Sleep(500);
        Menu("Smart Scan");
        Consent("Paker Smart Scan","Analyze installed programs",true);
        if(usageExists)Consent("Smart Usage","Include the local last-30-day",false);
        var profiles=Window("Paker Smart Scan");
        Control(profiles,"Show recommendations");
        bool home=HomeChecked(profiles);
        CloseModal(profiles);
        Console.WriteLine("Smart Scan Home profile selected: "+home);
        return home;
    }
    public static bool Run(int pid,string tool,string folder,string statistics) {
        processId=pid;
        main=Window("Paker App Manager",false,40);
        Control(main,"Refresh",70);
        bool eligible=NormalInput();
        Console.WriteLine("Default interactive desktop and recent input before test: "+eligible);
        bool homeBefore=ScanHome(false);
        if(eligible) {
            Menu("Smart Usage");
            var usage=Window("Smart Usage");
            Invoke(Control(usage,"Start measurement"));
            Consent("Smart Usage","Enable measurement until",true);
            Control(usage,"Stop measurement");
            CloseModal(usage);
        }
        bool continuouslyActive=eligible;
        using(var program=Process.Start(new ProcessStartInfo(tool,"\""+folder+"\""){UseShellExecute=false,WorkingDirectory=folder})) {
            try {
                Wait("preinstalled 7-Zip window",delegate {program.Refresh();return !program.HasExited && program.MainWindowHandle!=IntPtr.Zero;});
                if(program.SessionId!=Process.GetCurrentProcess().SessionId || !String.Equals(program.ProcessName,"7zFM",StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Preinstalled file manager not in this UI session");
                Console.WriteLine("PASS: verified the visible 7-Zip process in the same Windows session");
                if(eligible) {
                    for(int i=0;i<60;i++) {
                        int foreground;GetWindowThreadProcessId(GetForegroundWindow(),out foreground);
                        continuouslyActive &= NormalInput() && foreground==program.Id;
                        Thread.Sleep(250);
                    }
                    Invoke(Control(main,"Usage active "+(char)0x2014+" stop"));CheckInactive();
                }
                program.WaitForInputIdle(5000);
                Thread.Sleep(2000);
                bool hasData=System.IO.File.Exists(statistics);
                if(continuouslyActive && !hasData)throw new Exception("No report after sustained eligible foreground activity");
                if(!eligible && hasData)throw new Exception("Unexpected collection without usage consent");
                Console.WriteLine(continuouslyActive?"PASS: 7-Zip was foreground under normal measurement conditions":"SKIP: continuous Smart Usage requires an interactive Default desktop, recent natural input and 7-Zip in foreground");
                var homeAfter=ScanHome(hasData);
                if(!homeAfter)throw new Exception("Smart Scan did not select Home with the recognized tool running");
                if(homeBefore)Console.WriteLine("INCONCLUSIVE: pre-existing Home profile signal already present");
                else Console.WriteLine("PASS: opening the real 7-Zip file manager changed Home from unchecked to checked");
            } finally {
                if(!program.HasExited){program.CloseMainWindow();if(!program.WaitForExit(4000))program.Kill();}
            }
        }
        Thread.Sleep(1000);
        var restored=ScanHome(System.IO.File.Exists(statistics));
        if(restored!=homeBefore)throw new Exception("Profile did not return to baseline after closing the tool");
        if(!homeBefore)Console.WriteLine("PASS: Home signal disappeared again after closing the real tool");
        Post(main,0x10);
        return continuouslyActive;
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
    $tool = Join-Path $env:ProgramFiles '7-Zip\7zFM.exe'
    if (!(Test-Path -LiteralPath $tool -PathType Leaf)) { throw 'No preinstalled 7-Zip GUI available' }
    $folder = Join-Path $env:RUNNER_TEMP 'PakerEmptyTestFolder'
    New-Item -ItemType Directory -Path $folder | Out-Null
    try { $measured = [ConsentProbe]::Run($proc.Id,$tool,$folder,$usage) } catch { Write-Host $_.Exception.InnerException.StackTrace; throw }
    if (!$proc.WaitForExit(15000) -or $proc.ExitCode -ne 0) { throw 'Manager failed to exit cleanly' }
    $values = Get-ItemProperty $prefs
    if ($values.SmartProfiles -or $values.SmartHiddenApps -or $values.AutoUpdate -ne 0) { throw 'Unexpected stored preferences' }
    if (Test-Path "$usage.tmp") { throw 'Unexpected temporary history' }
    if (Test-Path $usage) {
        $raw = Get-Content -Raw -LiteralPath $usage
        if ($raw.Length -gt 262144 -or $raw -match '7zFM|7-Zip|PakerEmpty|\\|[/:][0-9]{2}:') { throw 'Unexpected history format' }
        $rows = @($raw | ConvertFrom-Json)
        if (!$rows.Count) { throw 'Empty report' }
        foreach ($row in $rows) {
            if (($row.PSObject.Properties.Name | Sort-Object) -join ',' -ne 'Capability,Day,Samples,Seconds' -or
                $row.Day -notmatch '^\d{4}-\d{2}-\d{2}$' -or $row.Capability -ne 'archive' -or $row.Samples -lt 1 -or
                $row.Seconds -lt 4*$row.Samples -or $row.Seconds -gt 10*$row.Samples) { throw 'Invalid or unexpected usage aggregate' }
        }
        Write-Host 'PASS: only category archive, day, seconds and sample count are stored'
    } elseif ($measured) { throw 'Usage data disappeared after exit' }
    else { Write-Host 'PASS: no usage report or temporary file created' }
    Write-Host 'PASS: no saved profile, hidden IDs or automatic updates' 
} finally {
    if (!$proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
    $remove = Start-Process -FilePath (Join-Path $install 'Odinstaluj.exe') -ArgumentList '/S' -Wait -PassThru
    if ($remove.ExitCode -ne 0 -or (Test-Path $reg) -or (Test-Path $exe)) { throw 'Cleanup failed' }
}
