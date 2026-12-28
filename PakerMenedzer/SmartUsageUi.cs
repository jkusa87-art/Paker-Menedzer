using Paker.Intelligence;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PakerMenedzer;

public sealed partial class MainForm
{
    private readonly System.Windows.Forms.Timer usageTimer=new(){Interval=5000};
    private readonly Button usageIndicator=new(){AutoSize=true,Visible=false};
    private UsageDay[] usageRows=Array.Empty<UsageDay>();
    private string? previousUsageCapability;
    private DateOnly previousUsageDay;
    private long previousUsageTick;
    private int usageTicks;
    private bool usageDirty;
    private static string UsagePath=>Path.Combine(App.DataDir,"smart-usage-v1.json");
    private static DateOnly UsageToday=>DateOnly.FromDateTime(DateTime.UtcNow);
    [StructLayout(LayoutKind.Sequential)] private struct LastInput { public uint Size; public uint Tick; }
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32.dll",SetLastError=true)] private static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder buffer,uint size,out uint needed);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool CloseDesktop(IntPtr desktop);
    private static bool InteractiveDesktop()
    {
        var handle=OpenInputDesktop(0,false,1);
        if(handle==IntPtr.Zero)return false;
        try {var name=new StringBuilder(64);return GetUserObjectInformation(handle,2,name,(uint)(name.Capacity*2),out _) && name.ToString().Equals("Default",StringComparison.OrdinalIgnoreCase);}
        finally {CloseDesktop(handle);}
    }
    private static string? CurrentUsageCapability()
    {
        try
        {
            if(!InteractiveDesktop())return null;
            var input=new LastInput{Size=(uint)Marshal.SizeOf<LastInput>()};
            if(!GetLastInputInfo(ref input) || unchecked((uint)Environment.TickCount-input.Tick)>60000)return null;
            var window=GetForegroundWindow(); if(window==IntPtr.Zero)return null;
            if(GetWindowThreadProcessId(window,out var pid)==0 || pid==0 || pid>int.MaxValue || pid==Environment.ProcessId)return null;
            using var process=Process.GetProcessById((int)pid);
            using var self=Process.GetCurrentProcess();
            return process.SessionId==self.SessionId ? SmartUsage.MapTool(process.ProcessName) : null;
        }
        catch {return null;}
    }
    private static UsageDay[] ReadUsage()
    {
        if(!File.Exists(UsagePath))return Array.Empty<UsageDay>();
        using var stream=new FileStream(UsagePath,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>SmartUsage.MaxFileBytes)throw new InvalidDataException("Smart Usage storage limit");
        var data=new byte[(int)stream.Length];stream.ReadExactly(data);
        return SmartUsage.Decode(data,UsageToday);
    }
    private static void WriteUsage(UsageDay[] rows)
    {
        Directory.CreateDirectory(App.DataDir);
        // Only bounded, validated aggregates are serialized; atomic replacement leaves no partial primary file.
        var temp=UsagePath+".tmp";
        File.WriteAllBytes(temp,SmartUsage.Encode(rows,UsageToday));
        File.Move(temp,UsagePath,true);
    }
    private void InitUsage()
    {
        usageTimer.Tick+=(_,_)=>SampleUsage();
        usageIndicator.Text=SText("Pomiar aktywny — zatrzymaj","Usage active — stop");
        Style(usageIndicator,false);
        usageIndicator.Click+=(_,_)=>StopUsage();
        FormClosed+=(_,_)=>{StopUsage(false);usageTimer.Dispose();};
        // Expire only old aggregates, not new collection; the collector never auto-starts.
        try { File.Delete(UsagePath+".tmp"); if(File.Exists(UsagePath))WriteUsage(ReadUsage()); } catch { }
    }
    private void SampleUsage()
    {
        if(!usageTimer.Enabled)return;
        var day=UsageToday;var tick=Stopwatch.GetTimestamp();var cap=CurrentUsageCapability();
        if(previousUsageTick!=0)
        {
            int seconds=SmartUsage.ObservedSeconds(previousUsageCapability,cap,previousUsageDay,day,StarszeNet.GetElapsedTime(previousUsageTick,tick).TotalSeconds);
            if(seconds>0){usageRows=SmartUsage.Record(usageRows,day,cap,seconds);usageDirty=true;}
        }
        previousUsageCapability=cap;previousUsageDay=day;previousUsageTick=tick;
        if(++usageTicks%12==0 && usageDirty)
            try { WriteUsage(usageRows);usageDirty=false; }
            catch { StopUsage(false,false); MessageBox.Show(this,SText("Nie można zapisać lokalnych statystyk. Pomiar zatrzymany.","Cannot save local statistics. Measurement stopped."),"Smart Usage"); }
    }
    private void StopUsage(bool notify=true,bool save=true)
    {
        bool wasRunning=usageTimer.Enabled;
        usageTimer.Stop();previousUsageTick=0;previousUsageCapability=null;usageIndicator.Visible=false;
        if(wasRunning)Text=L.S("title");
        if(wasRunning && save && usageDirty)
            try {WriteUsage(usageRows);} catch {if(notify)MessageBox.Show(this,SText("Nie udało się zapisać statystyk.","Could not save statistics."),"Smart Usage");}
        usageRows=Array.Empty<UsageDay>();usageDirty=false;
    }
    private void StartUsage()
    {
        if(usageTimer.Enabled)return;
        var consent=MessageBox.Show(this,SText(
            "Włączyć pomiar do zamknięcia Menedżera lub ręcznego zatrzymania? Co 5 sekund sprawdzamy tylko znane aktywne narzędzia w Twojej sesji; pomijamy bezczynność i zablokowany pulpit. Zapisujemy dzienne sumy czasu i próbek według kategorii (maks. 90 dni), nie nazwy aplikacji, tytuły okien, pliki ani znaczniki czasu. Bez wysyłania. Wynik przybliżony. Możesz zatrzymać lub usunąć dane w każdej chwili.",
            "Enable measurement until closing the Manager or stopping it? Every 5 seconds we check only recognized foreground tools in your session; idle time and locked desktop are skipped. We save daily category totals of time and samples (up to 90 days), not app names, window titles, files or timestamps. No upload. Estimates only. Stop or delete data anytime."),"Smart Usage",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
        if(consent!=DialogResult.Yes)return;
        try {usageRows=ReadUsage();} catch {MessageBox.Show(this,SText("Odczyt statystyk nie powiódł się. Usuń dane, aby rozpocząć ponownie.","Cannot read statistics. Delete the data to start again."),"Smart Usage");return;}
        previousUsageTick=0;previousUsageCapability=null;usageTicks=0;usageDirty=false;
        Text=L.S("title")+" — "+SText("Pomiar aktywny","Usage active");
        usageIndicator.Visible=true;usageTimer.Start();
    }
    private UsageDay[] UsageForReview()=>usageTimer.Enabled?usageRows:ReadUsage();
    private void DeleteUsage()
    {
        if(MessageBox.Show(this,SText("Zatrzymać pomiar i usunąć wszystkie lokalne statystyki użycia?","Stop measurement and delete all local usage statistics?"),"Smart Usage",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        StopUsage(false,false);
        try {File.Delete(UsagePath);File.Delete(UsagePath+".tmp");}
        catch {MessageBox.Show(this,SText("Nie udało się usunąć pliku statystyk.","Could not delete statistics file."),"Smart Usage");}
    }
    private void ShowUsage()
    {
        using var dialog=new Form{Text="Smart Usage",Width=720,Height=550,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink};
        var info=new Label{Dock=DockStyle.Top,Height=85,Padding=new Padding(12),Text=SText("Lokalne, przybliżone statystyki kategorii znanych narzędzi. Dni aktywności, nie liczba uruchomień. Pomiar tylko po zgodzie, do zamknięcia Menedżera. Wszystkie dane można usunąć.","Local estimated usage of recognized tool categories. Active days, not launch counts. Measurement only with consent until the Manager closes. All data can be deleted.")};
        var report=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Surface,ForeColor=Ink};
        var controls=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=60,Padding=new Padding(8),WrapContents=true};
        var start=new Button();var clear=new Button{Text=SText("Usuń statystyki","Delete statistics")};
        var reload=new Button{Text=SText("Odśwież","Refresh")};Style(start,true);Style(clear,false);Style(reload,false);
        void Refresh()
        {
            start.Text=usageTimer.Enabled?SText("Zatrzymaj pomiar","Stop measurement"):SText("Włącz pomiar","Start measurement");
            try
            {
                var data=UsageForReview();var day=UsageToday;
                report.Text=string.Join("\r\n\r\n",new[]{7,30,90}.Select(n=>SText("Ostatnie dni: ","Last days: ")+n+"\r\n"+
                    string.Join("\r\n",SmartUsage.Summarize(data,day,n).Select(r=>IntelligenceEngine.Label(r.Capability,SmartPl)+": "+(r.Seconds/60d).ToString("F1")+" min | "+SText("dni: ","days: ")+r.Days))));
            }
            catch {report.Text=SText("Nie można odczytać statystyk. Możesz je usunąć.","Cannot read statistics. You can delete them.");}
        }
        start.Click+=(_,_)=>{if(usageTimer.Enabled)StopUsage();else StartUsage();Refresh();};
        clear.Click+=(_,_)=>{DeleteUsage();Refresh();};reload.Click+=(_,_)=>Refresh();
        controls.Controls.Add(start);controls.Controls.Add(clear);controls.Controls.Add(reload);
        dialog.Controls.Add(report);dialog.Controls.Add(info);dialog.Controls.Add(controls);Refresh();dialog.ShowDialog(this);
    }
    private string[] AskUsageProfiles()
    {
        // History cannot silently affect the scan: user explicitly authorizes this optional input each time.
        if(!usageTimer.Enabled && !File.Exists(UsagePath))return Array.Empty<string>();
        if(MessageBox.Show(this,SText("Uwzględnić lokalne podsumowanie ostatnich 30 dni jako dodatkową wskazówkę do wyboru profili?","Include the local last-30-day summary as an additional profile hint?"),"Smart Usage",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return Array.Empty<string>();
        try
        {
            var evidence=SmartUsage.Preferences(UsageForReview(),UsageToday);
            if(evidence.Length==0)return Array.Empty<string>();
            var summary=string.Join("\r\n",evidence.Select(e=>{
                var profile=IntelligenceEngine.Profiles.Single(p=>p.Id==e.ProfileId);
                return (SmartPl?profile.Pl:profile.En)+": "+e.ActiveDays+SText(" dni / "," days / ")+(e.RecentSeconds/60d).ToString("F1")+SText(" min (7 dni)"," min (7 days)");
            }));
            return MessageBox.Show(this,SText("Dopasowania na podstawie aktywności (szacunki):\r\n","Activity-based hints (estimates):\r\n")+summary+
                SText("\r\n\r\nUwzględnić te podpowiedzi w edytowalnym wyborze profili?","\r\n\r\nInclude these hints in the editable profile selection?"),"Smart Usage",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes
                ? evidence.Select(e=>e.ProfileId).ToArray() : Array.Empty<string>();
        }
        catch{return Array.Empty<string>();}
    }
}
