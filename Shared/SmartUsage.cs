using System.Text.Json;

namespace Paker.Intelligence;

// Coarse, local daily capability aggregates only. No raw executables, paths, titles, timestamps or file contents.
public sealed record UsageDay(DateOnly Day,string Capability,int Seconds,int Samples);
public sealed record UsageTotal(string Capability,int Seconds,int Samples,int Days);
public static class SmartUsage
{
    public const int RetentionDays=90;
    public const int MaxFileBytes=256*1024;
    private static readonly HashSet<string> Allowed=IntelligenceEngine.Profiles.SelectMany(p=>p.Needs).ToHashSet(StringComparer.Ordinal);
    private static readonly Dictionary<string,string> PakerTools=new(StringComparer.OrdinalIgnoreCase)
    {
        ["Paker"]="archive", ["PakerReader"]="pdf-read", ["Office by Paker"]="documents", ["PakerEditor"]="pdf-edit",
        ["PakerPDF"]="pdf-print", ["WiFi Scanner by Paker"]="network", ["Disk Tools by Paker"]="disk-health",
        ["Partition Tools by Paker"]="partition", ["PakerIPScanner"]="network", ["SystemRepair"]="repair",
        ["Battery Info by Paker"]="battery", ["HardCheck"]="hardware", ["Gamepad Calibration by Paker"]="gamepad",
        ["Prosty Skaner Dokumentów by Paker"]="scan", ["Radio by Paker"]="radio", ["Video by Paker"]="video-stream",
        ["Photo by Paker"]="photo-edit", ["Screen Recorder by Paker"]="record", ["Backup by Paker"]="backup"
    };
    public static string? MapTool(string? processName)
    {
        if(string.IsNullOrEmpty(processName))return null;
        return PakerTools.GetValueOrDefault(processName) ?? IntelligenceEngine.RunningCapabilities(new[]{processName}).SingleOrDefault();
    }
    public static bool ValidCapability(string? cap)=>cap!=null && Allowed.Contains(cap);
    public static UsageDay[] Normalize(IEnumerable<UsageDay> rows,DateOnly today)
    {
        var first=today.AddDays(-(RetentionDays-1));
        return rows.Where(r=>r!=null && r.Day>=first && r.Day<=today && ValidCapability(r.Capability)
                && r.Seconds>0 && r.Seconds<=86400 && r.Samples>0 && r.Samples<=17280 && r.Samples<=r.Seconds)
            .GroupBy(r=>(r.Day,r.Capability))
            .Select(g=>g.OrderByDescending(r=>r.Seconds).ThenByDescending(r=>r.Samples).First())
            .OrderBy(r=>r.Day).ThenBy(r=>r.Capability,StringComparer.Ordinal).ToArray();
    }
    // Count only consecutive observations of the same recognized capability (not launches).
    public static int ObservedSeconds(string? previous,string? current,DateOnly prevDay,DateOnly day,double elapsedSeconds)
        => prevDay==day && ValidCapability(current) && current==previous && double.IsFinite(elapsedSeconds)
           && elapsedSeconds>=4 && elapsedSeconds<=10 ? (int)Math.Floor(elapsedSeconds) : 0;
    public static UsageDay[] Record(IEnumerable<UsageDay> rows,DateOnly today,string? cap,int seconds)
    {
        var valid=Normalize(rows,today).ToList();
        if(!ValidCapability(cap) || seconds<4 || seconds>10)return valid.ToArray();
        // Bound total recorded active time per day, even for malformed imported state.
        if(valid.Where(r=>r.Day==today).Sum(r=>(long)r.Seconds)+seconds>86400)return valid.ToArray();
        int i=valid.FindIndex(r=>r.Day==today && r.Capability==cap);
        if(i<0)valid.Add(new(today,cap!,seconds,1));
        else if(valid[i].Samples<17280)valid[i]=valid[i] with {Seconds=valid[i].Seconds+seconds,Samples=valid[i].Samples+1};
        return Normalize(valid,today);
    }
    public static UsageTotal[] Summarize(IEnumerable<UsageDay> rows,DateOnly today,int days)
    {
        if(days is not (7 or 30 or 90))throw new ArgumentOutOfRangeException(nameof(days));
        var start=today.AddDays(1-days);
        return Normalize(rows,today).Where(r=>r.Day>=start).GroupBy(r=>r.Capability)
            .Select(g=>new UsageTotal(g.Key,g.Sum(r=>r.Seconds),g.Sum(r=>r.Samples),g.Count()))
            .OrderByDescending(r=>r.Seconds).ThenByDescending(r=>r.Days).ThenBy(r=>r.Capability,StringComparer.Ordinal).ToArray();
    }
    // Only suggest a profile after a modest amount of evidence; never infer installation or replacement.
    public static string[] SuggestProfiles(IEnumerable<UsageDay> rows,DateOnly today,int days=30)
        => IntelligenceEngine.InferActiveProfiles(Summarize(rows,today,days).Where(r=>r.Seconds>=60).Select(r=>r.Capability));
    public static byte[] Encode(IEnumerable<UsageDay> rows,DateOnly today)
    {
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(Normalize(rows,today));
        if(bytes.Length>MaxFileBytes)throw new InvalidDataException("Smart Usage storage limit");
        return bytes;
    }
    public static UsageDay[] Decode(byte[] bytes,DateOnly today)
    {
        if(bytes.Length==0 || bytes.Length>MaxFileBytes)throw new InvalidDataException("Smart Usage storage limit");
        try { return Normalize(JsonSerializer.Deserialize<UsageDay[]>(bytes) ?? Array.Empty<UsageDay>(),today); }
        catch(JsonException e){throw new InvalidDataException("Invalid Smart Usage data",e);}
    }
}
