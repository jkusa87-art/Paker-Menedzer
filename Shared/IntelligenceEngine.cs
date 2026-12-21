namespace Paker.Intelligence;

// SDK-ready, platform-independent local rules. No network, file contents or usage history.
public sealed record SmartProfile(string Id, string Pl, string En, string[] Needs);
public sealed record SmartApp(string Id, string Title, bool Installed, bool Ready, bool Update,
    string[]? Capabilities = null);
public sealed record SmartRecommendation(SmartApp App, string Capability, bool Installable);
public sealed record SmartHardware(int LogicalProcessors, long MemoryBytes, long FreeBytes);

public static class IntelligenceEngine
{
    public const int ContractVersion = 1;
    public static readonly SmartProfile[] Profiles =
    {
        new("office", "Dokumenty i biuro", "Documents & office", new[]{"documents","pdf-read","pdf-edit","scan","pdf-print"}),
        new("service", "Serwis komputerowy i dyski", "PC & disk service", new[]{"disk-health","partition","hardware","repair","network","backup","battery"}),
        new("video", "Wideo i dźwięk", "Video & audio", new[]{"video-edit","audio-edit","record","video-play"}),
        new("photo", "Grafika i fotografia", "Graphics & photography", new[]{"photo-edit","scan"}),
        new("games", "Gry", "Gaming", new[]{"games","gamepad","hardware"}),
        new("developer", "Programowanie", "Development", new[]{"code","git","network"}),
        new("security", "Bezpieczeństwo i prywatność", "Security & privacy", new[]{"backup","vault","security"}),
        new("home", "Dom i multimedia", "Home & media", new[]{"files","archive","pdf-read","video-play","video-stream","radio","backup"})
    };
    private static readonly Dictionary<string,string[]> Known = new(StringComparer.Ordinal)
    {
        ["office"]=new[]{"documents"}, ["pdf-reader"]=new[]{"pdf-read"}, ["pdf-editor"]=new[]{"pdf-edit"},
        ["print-to-pdf"]=new[]{"pdf-print"}, ["scan"]=new[]{"scan"}, ["paker"]=new[]{"archive"},
        ["disk-tools"]=new[]{"disk-health"}, ["partition-tools"]=new[]{"partition"},
        ["hardcheck"]=new[]{"hardware"}, ["battery-info"]=new[]{"battery"}, ["system-repair"]=new[]{"repair"},
        ["wifi-scanner"]=new[]{"network"}, ["ip-scanner"]=new[]{"network"}, ["phone-backup"]=new[]{"backup"},
        ["backup"]=new[]{"backup"}, ["recorder"]=new[]{"record"}, ["photo"]=new[]{"photo-edit"},
        ["radio"]=new[]{"radio"}, ["video"]=new[]{"video-stream"}, ["gamepad-calibration"]=new[]{"gamepad"}, ["paker-safe"]=new[]{"vault"},
        ["ai-security"]=new[]{"security"}
    };
    // These are evidence of existing capability, not claims about user occupation.
    private static readonly (string Capability, string[] Windows, string[] Android)[] External =
    {
        ("documents", new[]{"Microsoft Office","Microsoft 365","LibreOffice","OnlyOffice"}, new[]{"com.microsoft.office.word","com.microsoft.office.officehubrow","com.microsoft.office.excel","cn.wps.moffice_eng"}),
        ("pdf-read", new[]{"Adobe Acrobat Reader","SumatraPDF","Foxit PDF Reader"}, new[]{"com.adobe.reader"}),
        ("pdf-edit", new[]{"PDF-XChange Editor","Adobe Acrobat Pro"}, new[]{"com.xodo.pdf.reader"}),
        ("video-edit", new[]{"DaVinci Resolve","Adobe Premiere Pro","Shotcut","Kdenlive","CapCut"}, new[]{"com.lemon.lvoverseas","com.nexstreaming.app.kinemasterfree"}),
        ("audio-edit", new[]{"Audacity","REAPER"}, Array.Empty<string>()),
        ("video-play", new[]{"VLC media player","MPC-HC"}, new[]{"org.videolan.vlc"}),
        ("record", new[]{"OBS Studio"}, Array.Empty<string>()),
        ("archive", new[]{"7-Zip","WinRAR","WinZip"}, new[]{"ru.zdevs.zarchiver"}),
        ("games", new[]{"Steam","GOG GALAXY","Epic Games Launcher"}, Array.Empty<string>()),
        ("photo-edit", new[]{"GIMP","Adobe Photoshop","Paint.NET","Krita"}, new[]{"com.adobe.lrmobile","com.niksoftware.snapseed"}),
        ("disk-health", new[]{"CrystalDiskInfo","Hard Disk Sentinel"}, Array.Empty<string>()),
        ("partition", new[]{"DiskGenius","GParted","MiniTool Partition Wizard"}, Array.Empty<string>()),
        ("hardware", new[]{"HWiNFO","CPU-Z","GPU-Z"}, new[]{"com.cpuid.cpu_z"}),
        ("backup", new[]{"Veeam Agent","Macrium Reflect","Acronis True Image"}, Array.Empty<string>()),
        ("code", new[]{"Visual Studio Code","Microsoft Visual Studio","JetBrains Rider"}, new[]{"com.termux"}),
        ("git", new[]{"Git","GitHub Desktop"}, Array.Empty<string>()),
        ("vault", new[]{"KeePass","Bitwarden"}, new[]{"com.x8bit.bitwarden"})
    };
    public static string[] Capabilities(SmartApp app)
    {
        var allowed = Profiles.SelectMany(p => p.Needs).ToHashSet(StringComparer.Ordinal);
        return (Known.GetValueOrDefault(app.Id) ?? Array.Empty<string>())
            .Concat(app.Capabilities ?? Array.Empty<string>()).Where(allowed.Contains).Distinct().ToArray();
    }
    // Exact currently open executable names; no path, title, time or history.
    private static readonly Dictionary<string,string> Running = new(StringComparer.OrdinalIgnoreCase)
    {
        ["winword"]="documents", ["excel"]="documents", ["powerpnt"]="documents", ["soffice"]="documents",
        ["AcroRd32"]="pdf-read", ["SumatraPDF"]="pdf-read", ["PDFXEdit"]="pdf-edit", ["Resolve"]="video-edit",
        ["shotcut"]="video-edit", ["kdenlive"]="video-edit", ["audacity"]="audio-edit", ["vlc"]="video-play",
        ["obs64"]="record", ["7zFM"]="archive", ["WinRAR"]="archive", ["steam"]="games", ["Photoshop"]="photo-edit",
        ["krita"]="photo-edit", ["DiskGenius"]="partition", ["DiskInfo64"]="disk-health", ["DiskInfo32"]="disk-health",
        ["HWiNFO64"]="hardware", ["Code"]="code", ["devenv"]="code"
    };
    public static HashSet<string> RunningCapabilities(IEnumerable<string> names) => names
        .Where(Running.ContainsKey).Select(n=>Running[n]).ToHashSet(StringComparer.Ordinal);

    public static string[] InferActiveProfiles(IEnumerable<string> active)
    {
        var signals=active.ToHashSet(StringComparer.Ordinal);
        return Profiles.Where(p=>p.Id switch
        {
            "office"=>signals.Overlaps(new[]{"documents","pdf-read","pdf-edit"}),
            "video"=>signals.Overlaps(new[]{"video-edit","video-play","audio-edit","record"}),
            "service"=>signals.Overlaps(new[]{"partition","disk-health","hardware"}),
            "developer"=>signals.Contains("code"), "photo"=>signals.Contains("photo-edit"),
            "games"=>signals.Contains("games"), "home"=>signals.Contains("archive"), _=>false
        }).Select(p=>p.Id).ToArray();
    }

    public static HashSet<string> ExternalCapabilities(IEnumerable<string> inventory, bool android)
    {
        var items = inventory.ToArray();
        return External.Where(e => items.Any(item => (android ? e.Android : e.Windows).Any(alias =>
            item.Equals(alias, StringComparison.OrdinalIgnoreCase) || (!android && item.StartsWith(alias + " ", StringComparison.OrdinalIgnoreCase)))))
            .Select(e => e.Capability).ToHashSet(StringComparer.Ordinal);
    }
    public static HashSet<string> Covered(IEnumerable<SmartApp> apps, IEnumerable<string> external) =>
        apps.Where(a => a.Installed).SelectMany(Capabilities).Concat(external).ToHashSet(StringComparer.Ordinal);
    public static string[] Infer(IEnumerable<SmartApp> apps, IEnumerable<string> external)
    {
        var covered = Covered(apps, external);
        return Profiles.Where(p => p.Needs.Count(covered.Contains) >= 2 ||
            (p.Id == "video" && covered.Contains("video-edit")) ||
            (p.Id == "service" && (covered.Contains("disk-health") || covered.Contains("partition"))) ||
            (p.Id == "photo" && covered.Contains("photo-edit")) ||
            (p.Id == "office" && covered.Contains("documents")) ||
            (p.Id == "developer" && covered.Contains("code")) ||
            (p.Id == "games" && covered.Contains("games")))
            .Select(p=>p.Id).ToArray();
    }
    public static string[] Needs(IEnumerable<string> profiles) =>
        Profiles.Where(p=>profiles.Contains(p.Id)).SelectMany(p=>p.Needs).Distinct().ToArray();
    public static SmartRecommendation[] Recommend(IEnumerable<SmartApp> apps, IEnumerable<string> profiles, IEnumerable<string> external)
    {
        var list = apps.ToArray();
        var covered = Covered(list, external);
        var needs = Needs(profiles);
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var output = new List<SmartRecommendation>();
        // Exhaust ready apps before listing unavailable alternatives: a future release
        // must never hide an installable app for a later capability.
        foreach (var ready in new[] { true, false })
        {
            while (true)
            {
                // Prefer a tool that fills the most remaining selected needs. Recompute
                // after each choice so existing coverage and earlier picks are respected.
                var candidate = list.Where(a=>!a.Installed && a.Ready==ready && !chosen.Contains(a.Id))
                    .Select(a=>{
                        var caps=Capabilities(a).ToHashSet(StringComparer.Ordinal);
                        return (App:a, Missing:needs.Where(n=>!covered.Contains(n) && caps.Contains(n)).ToArray());
                    })
                    .Where(x=>x.Missing.Length>0)
                    .OrderByDescending(x=>x.Missing.Length).ThenBy(x=>x.App.Id,StringComparer.Ordinal)
                    .FirstOrDefault();
                if(candidate.App == null) break;
                chosen.Add(candidate.App.Id);
                output.Add(new(candidate.App, candidate.Missing[0], candidate.App.Ready));
                foreach(var cap in Capabilities(candidate.App)) covered.Add(cap);
            }
        }
        return output.ToArray();
    }
    // Optional alternatives, separate from missing capabilities; never uninstall existing apps.
    public static SmartApp[] PakerAlternatives(IEnumerable<SmartApp> apps, IEnumerable<string> profiles, IEnumerable<string> external)
    {
        var needs=Needs(profiles).Intersect(external,StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        return apps.Where(a=>!a.Installed && Capabilities(a).Any(needs.Contains))
            .OrderByDescending(a=>a.Ready).ThenByDescending(a=>Capabilities(a).Count(needs.Contains))
            .ThenBy(a=>a.Id,StringComparer.Ordinal).ToArray();
    }
    public static string[] Unfilled(IEnumerable<SmartApp> apps, IEnumerable<string> profiles, IEnumerable<string> external)
    {
        var list = apps.ToArray();
        var covered = Covered(list, external);
        covered.UnionWith(list.Where(a=>a.Ready).SelectMany(Capabilities));
        return Needs(profiles).Where(n=>!covered.Contains(n)).ToArray();
    }
    public static string ProfileCapabilityLabels(SmartApp app, IEnumerable<string> profiles, bool pl) =>
        string.Join(", ", Needs(profiles).Intersect(Capabilities(app),StringComparer.Ordinal).Select(c=>Label(c,pl)));
    public static string Label(string capability, bool pl) => capability switch
    {
        "documents"=>pl?"edycja dokumentów":"document editing", "pdf-read"=>pl?"odczyt PDF":"PDF reading",
        "pdf-edit"=>pl?"edycja PDF":"PDF editing", "pdf-print"=>pl?"druk do PDF":"PDF printing",
        "scan"=>pl?"skanowanie":"scanning", "disk-health"=>pl?"diagnostyka dysków":"disk health",
        "partition"=>pl?"partycjonowanie":"partitioning", "hardware"=>pl?"diagnostyka sprzętu":"hardware diagnostics",
        "repair"=>pl?"naprawa systemu":"system repair", "network"=>pl?"diagnostyka sieci":"network diagnostics",
        "backup"=>pl?"kopie zapasowe":"backup", "video-edit"=>pl?"montaż wideo":"video editing",
        "audio-edit"=>pl?"edycja dźwięku":"audio editing", "record"=>pl?"nagrywanie ekranu":"screen recording",
        "video-play"=>pl?"odtwarzanie wideo":"video playback", "photo-edit"=>pl?"edycja zdjęć":"photo editing",
        "gamepad"=>pl?"obsługa kontrolera":"controller tools", "code"=>pl?"edycja kodu":"code editing",
        "git"=>"Git", "vault"=>pl?"sejf danych":"data vault", "security"=>pl?"ochrona systemu":"system protection",
        "files"=>pl?"zarządzanie plikami":"file management", "archive"=>pl?"archiwizacja ZIP/7z":"ZIP/7z archiving",
        "battery"=>pl?"diagnostyka baterii":"battery diagnostics", "games"=>pl?"platforma gier":"gaming platform",
        "video-stream"=>pl?"wideo online":"online video", "radio"=>pl?"radio":"radio", _=>capability
    };
    public static string Alternatives(IEnumerable<string> needs, bool android, bool pl)
    {
        var labels = new List<string>();
        foreach(var need in needs.Distinct())
        {
            var names = (need,android) switch
            {
                ("video-edit",false)=>"Shotcut, Kdenlive",
                ("video-edit",true)=>"CapCut, KineMaster",
                ("audio-edit",false)=>"Audacity",
                ("video-play",_)=>"VLC",
                ("code",false)=>"Visual Studio Code",
                ("git",false)=>"Git",
                ("documents",false)=>"LibreOffice",
                ("pdf-read",false)=>"SumatraPDF",
                ("archive",false)=>"7-Zip",
                ("vault",_)=>"Bitwarden",
                _=>""
            };
            if(names.Length>0) labels.Add(Label(need,pl)+": "+names);
        }
        return string.Join("; ",labels);
    }
    public static bool LowStorage(SmartHardware h) => h.FreeBytes>=0 && h.FreeBytes<512L*1024*1024;
    public static string HardwareSummary(SmartHardware h, bool pl)
    {
        string GiB(long v) => v < 0 ? (pl?"nieznane":"unknown") : $"{v / 1073741824d:F1} GB";
        return (pl?"Procesory logiczne: ":"Logical processors: ")+h.LogicalProcessors+
            (pl?" | Pamięć dostępna dla procesu/systemu: ":" | Process/system memory budget: ")+GiB(h.MemoryBytes)+
            (pl?" | Wolne miejsce: ":" | Free storage: ")+GiB(h.FreeBytes)+
            (LowStorage(h)?(pl?" | Mało wolnego miejsca":" | Low storage"):"");
    }
}

// Explicit feedback stores only bounded catalogue IDs; no names or usage history.
public static class SmartFeedback
{
    public static string[] Normalize(IEnumerable<string> ids) => ids.Where(id=>Paker.Security.ReleaseIntegrity.IsId(id))
        .Distinct(StringComparer.Ordinal).OrderBy(id=>id,StringComparer.Ordinal).Take(200).ToArray();
    public static SmartApp[] Filter(IEnumerable<SmartApp> apps, IEnumerable<string> hidden)
    {
        var ids=Normalize(hidden).ToHashSet(StringComparer.Ordinal);
        return apps.Where(a=>a.Installed || !ids.Contains(a.Id)).ToArray();
    }
}

// Versioned local workspace contract. Only catalogue IDs can cross device boundaries.
public static class SmartWorkspace
{
    public const int PackFormat = 1;
    public const int MaxPackBytes = 32768;
    public const int MaxApps = 200;

    public static string[] ProfileIds(IEnumerable<string> ids)
    {
        var selected = ids.ToHashSet(StringComparer.Ordinal);
        return IntelligenceEngine.Profiles.Where(p=>selected.Contains(p.Id)).Select(p=>p.Id).ToArray();
    }
    public static SmartApp[] PersonalCatalog(IEnumerable<SmartApp> apps, IEnumerable<string> profiles, string? query = null)
    {
        var needs = IntelligenceEngine.Needs(ProfileIds(profiles)).ToHashSet(StringComparer.Ordinal);
        var term = (query ?? "").Trim();
        return apps.Select(a=>(App:a,Score:IntelligenceEngine.Capabilities(a).Count(needs.Contains)))
            .Where(x=>x.Score>0 && (term.Length==0 || x.App.Title.Contains(term,StringComparison.CurrentCultureIgnoreCase) || x.App.Id.Contains(term,StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x=>x.Score).ThenBy(x=>x.App.Installed).ThenByDescending(x=>x.App.Ready)
            .ThenBy(x=>x.App.Title,StringComparer.CurrentCultureIgnoreCase).ThenBy(x=>x.App.Id,StringComparer.Ordinal)
            .Select(x=>x.App).ToArray();
    }
    private static bool ValidId(string? value) => Paker.Security.ReleaseIntegrity.IsId(value);
    public static byte[] EncodePack(IEnumerable<string> ids)
    {
        var list=ids.ToArray();
        if(list.Length==0 || list.Length>MaxApps || list.Any(id=>!ValidId(id)) || list.Distinct(StringComparer.Ordinal).Count()!=list.Length)
            throw new InvalidDataException("Invalid catalogue ID list.");
        var data=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new {format=PackFormat,apps=list});
        if(data.Length>MaxPackBytes) throw new InvalidDataException("Pack too large.");
        return data;
    }
    public static string[] DecodePack(byte[] data)
    {
        if(data.Length==0 || data.Length>MaxPackBytes) throw new InvalidDataException("Invalid pack size.");
        try
        {
            using var doc=System.Text.Json.JsonDocument.Parse(data,new System.Text.Json.JsonDocumentOptions{MaxDepth=4});
            var root=doc.RootElement;
            if(root.ValueKind!=System.Text.Json.JsonValueKind.Object) throw new InvalidDataException("Invalid pack.");
            var fields=root.EnumerateObject().Select(p=>p.Name).ToArray();
            if(fields.Length!=2 || fields.Distinct(StringComparer.Ordinal).Count()!=2 || !fields.Contains("format") || !fields.Contains("apps")
                || !root.GetProperty("format").TryGetInt32(out var v) || v!=PackFormat) throw new InvalidDataException("Unsupported pack format.");
            var apps=root.GetProperty("apps");
            if(apps.ValueKind!=System.Text.Json.JsonValueKind.Array || apps.GetArrayLength()==0 || apps.GetArrayLength()>MaxApps)
                throw new InvalidDataException("Invalid pack app list.");
            var ids=apps.EnumerateArray().Select(e=>e.ValueKind==System.Text.Json.JsonValueKind.String?e.GetString():null).ToArray();
            if(ids.Any(id=>!ValidId(id)) || ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length) throw new InvalidDataException("Invalid catalogue IDs.");
            return ids.Select(id=>id!).ToArray();
        }
        catch(System.Text.Json.JsonException e){throw new InvalidDataException("Invalid pack JSON.",e);}
        catch(InvalidOperationException e){throw new InvalidDataException("Invalid pack value.",e);}
    }
    public static byte[] ReadPack(Stream stream)
    {
        using var buffer = new MemoryStream();
        var chunk=new byte[4096];
        int n;
        while((n=stream.Read(chunk,0,Math.Min(chunk.Length,MaxPackBytes+1-(int)buffer.Length)))>0)
        {
            buffer.Write(chunk,0,n);
            if(buffer.Length>MaxPackBytes) throw new InvalidDataException("Pack too large.");
        }
        return buffer.ToArray();
    }
    public static SmartApp[] ResolvePack(IEnumerable<string> ids, IEnumerable<SmartApp> catalog)
    {
        var selected = ids.Where(ValidId).ToHashSet(StringComparer.Ordinal);
        return catalog.Where(a=>selected.Contains(a.Id) && !a.Installed && a.Ready).DistinctBy(a=>a.Id).ToArray();
    }
}

// Optional publisher-declared constraints. Unknown inputs never become a positive result.
public sealed class SmartRequirements
{
    [System.Text.Json.Serialization.JsonPropertyName("minRamMiB")] public long? MinRamMiB {get;set;}
    [System.Text.Json.Serialization.JsonPropertyName("minLogicalProcessors")] public int? MinLogicalProcessors {get;set;}
    [System.Text.Json.Serialization.JsonPropertyName("architectures")] public string[]? Architectures {get;set;}
}
public sealed class SmartPlatformRequirements
{
    [System.Text.Json.Serialization.JsonPropertyName("windows")] public SmartRequirements? Windows {get;set;}
    [System.Text.Json.Serialization.JsonPropertyName("android")] public SmartRequirements? Android {get;set;}
}
public sealed record SmartHardwareFacts(long PhysicalMemoryBytes,int LogicalProcessors,string? Architecture,long AppDataFreeBytes, int? AndroidApi = null, string[]? AndroidAbis = null);
public enum SmartFit { Unknown, MeetsDeclared, Mismatch }
public static class SmartDiagnostics
{
    private static readonly string[] Architectures={"x64","x86","arm64","arm"};
    public static SmartFit Assess(SmartRequirements? requirements,SmartHardwareFacts facts)
    {
        if(requirements==null)return SmartFit.Unknown;
        if(requirements.MinRamMiB is <=0 or >1048576 || requirements.MinLogicalProcessors is <=0 or >1024 ||
            (requirements.Architectures!=null && (requirements.Architectures.Length==0 || requirements.Architectures.Length>4 || requirements.Architectures.Any(a=>!Architectures.Contains(a,StringComparer.OrdinalIgnoreCase)))))
            return SmartFit.Unknown;
        bool declared=false,unknown=false,mismatch=false;
        if(requirements.MinRamMiB is long ram){declared=true;if(facts.PhysicalMemoryBytes<=0)unknown=true;else if(facts.PhysicalMemoryBytes<ram*1048576L)mismatch=true;}
        if(requirements.MinLogicalProcessors is int cpus){declared=true;if(facts.LogicalProcessors<=0)unknown=true;else if(facts.LogicalProcessors<cpus)mismatch=true;}
        if(requirements.Architectures is string[] arch){declared=true;if(!Architectures.Contains(facts.Architecture??"",StringComparer.OrdinalIgnoreCase))unknown=true;else if(!arch.Contains(facts.Architecture!,StringComparer.OrdinalIgnoreCase))mismatch=true;}
        return mismatch?SmartFit.Mismatch:!declared||unknown?SmartFit.Unknown:SmartFit.MeetsDeclared;
    }
    public static string FitLabel(SmartFit fit,bool pl)=>fit switch{
        SmartFit.Mismatch=>pl?"nie spełnia zadeklarowanego parametru":"declared requirement not met",
        SmartFit.MeetsDeclared=>pl?"spełnia zadeklarowane parametry (nie gwarancja działania)":"meets declared checks (not a compatibility guarantee)",
        _=>pl?"zgodność nieustalona":"compatibility unknown"};
    // Review only. Overlap does not prove redundancy or lack of use.
    public static (string Capability,SmartApp[] Apps)[] Overlaps(IEnumerable<SmartApp> apps) =>
        apps.Where(a=>a.Installed).SelectMany(a=>IntelligenceEngine.Capabilities(a).Select(c=>(Capability:c,App:a)))
            .GroupBy(x=>x.Capability,StringComparer.Ordinal).Select(g=>(Capability:g.Key,Apps:g.Select(x=>x.App).DistinctBy(a=>a.Id).ToArray()))
            .Where(x=>x.Apps.Length>=2).OrderBy(x=>x.Capability,StringComparer.Ordinal).ToArray();
    // No action/command returned: repair recommendations are review-only.
    public static string RepairState(bool installed,bool? pathFound,bool update,bool ready,bool badRelease)
    {
        if(!installed)return "not-installed";
        if(pathFound==false)return "path-not-confirmed";
        if(badRelease)return "previous-update-failed";
        if(update && ready)return "update-available";
        if(pathFound==null || !ready)return "check-manually";
        return "no-obvious-issue";
    }
}
public static class SmartPortable
{
    // Exact publisher/repo templates observed in stable GitHub releases; no general ZIP guessing.
    private static readonly Dictionary<string,string> Official=new(StringComparer.OrdinalIgnoreCase){
        ["jkusa87-art/Paker"]="Paker-{version}-przenosny.zip",
        ["jkusa87-art/PDF-Reader-by-Paker"]="PDFReader-{version}-przenosny.zip",
        ["jkusa87-art/PDF-Editor-by-Paker"]="PDFEditor-{version}-przenosny.zip",
        ["jkusa87-art/IP-Scanner-by-Paker"]="IPScanner-{version}-przenosny.zip"
    };
    public static string? Name(string repo,string? tag)
    {
        if(!Paker.Security.ReleaseIntegrity.IsRepo(repo) || !Paker.Security.ReleaseIntegrity.IsTag(tag) || !Official.TryGetValue(repo,out var template))return null;
        return Paker.Security.ReleaseIntegrity.ResolveAsset(template,tag!,".zip");
    }
}


/// <summary>Source-checked release configuration, not a binary audit or performance benchmark.
/// Exact stable repo/tag/asset/package only; new releases revert to unknown.</summary>
public sealed record SmartReleaseBuild(string Repo,string Tag,string Asset,string? Package,string Commit,string Source,string[]? Architectures,int? MinAndroidApi);
public static class SmartReleaseRequirements
{
    private static readonly SmartReleaseBuild[] Builds={
        new("jkusa87-art/Paker", "v1.8.16", "Paker-Windows.exe", null, "4dd520d66dd02ef73ee04f1d6aca7b2e46b7b1f5", "Paker/Paker.csproj", new[]{"x64"}, null),
        new("jkusa87-art/Paker", "v1.8.16", "Paker-Android.apk", "io.github.jkusa87art.paker", "4dd520d66dd02ef73ee04f1d6aca7b2e46b7b1f5", "PakerAndroid/PakerAndroid.csproj", new[]{"arm64-v8a","armeabi-v7a","x86_64"}, 26),
        new("jkusa87-art/PDF-Reader-by-Paker", "v0.11.7", "PDFReader-Windows.exe", null, "187955e051bdb49b46e1a634f4725a7a8804e0a8", ".github/workflows/wydanie.yml", new[]{"x64"}, null),
        new("jkusa87-art/PDF-Reader-by-Paker", "v0.11.7", "PDFReader-Android.apk", "io.github.jkusa87art.pakerreader", "187955e051bdb49b46e1a634f4725a7a8804e0a8", "PakerReaderAndroid/PakerReaderAndroid.csproj", new[]{"arm64-v8a","armeabi-v7a","x86_64"}, 26),
        new("jkusa87-art/PDF-Editor-by-Paker", "v0.20.10", "PDFEditor-Windows.exe", null, "f97cefd8c740e7b3898762947e5ea974e72eb0f0", ".github/workflows/wydanie.yml", new[]{"x64"}, null),
        new("jkusa87-art/PDF-Editor-by-Paker", "v0.20.10", "PDFEditor-Android.apk", "io.github.jkusa87art.pakereditor", "f97cefd8c740e7b3898762947e5ea974e72eb0f0", "PakerEditorAndroid/PakerEditorAndroid.csproj", new[]{"arm64-v8a","armeabi-v7a","x86_64"}, 26),
        new("jkusa87-art/IP-Scanner-by-Paker", "v0.3.6", "IPScanner-Windows.exe", null, "3416cf9ec9b86e3a6d208857118cdb221e536d86", ".github/workflows/wydanie.yml", new[]{"x64"}, null),
        new("jkusa87-art/WiFi-Scanner-by-Paker", "v1.1.15", "WiFiScanner-Android.apk", "io.github.jkusa87art.wifiscanner", "779f2a519f86186c2b9f946435b6dac0eaa048de", "android/app/build.gradle", null, 24),
        new("jkusa87-art/Battery-Info-by-Paker", "v0.6.13", "BatteryInfo-Android.apk", "pl.paker.batteryinfo", "4360470964664e998d969150736c163aadd29b12", "android/app/build.gradle", null, 26),
        new("jkusa87-art/HardCheck-by-Paker", "v0.1.17", "HardCheck-Android.apk", "io.github.jkusa87art.hardcheck", "ea5b836ccd3270b94ec231b38037b2df305b8d7b", "android/app/build.gradle", null, 24)
    };
    public static SmartReleaseBuild? Find(string repo,string? tag,string? asset,string? package=null)
    {
        var match=Builds.FirstOrDefault(b=>string.Equals(b.Repo,repo,StringComparison.OrdinalIgnoreCase) && b.Tag==tag && b.Asset==asset && b.Package==package);
        return match==null?null:match with {Architectures=match.Architectures?.ToArray()};
    }
    public static SmartFit AssessBuild(SmartReleaseBuild? build, SmartHardwareFacts facts)
    {
        if(build==null)return SmartFit.Unknown;
        if(build.Package==null)
        {
            // x64 Windows installer on ARM64 may run under emulation; do not claim incompatibility or success.
            return facts.Architecture?.ToLowerInvariant() switch { "x64"=>SmartFit.MeetsDeclared, "x86" or "arm"=>SmartFit.Mismatch, _=>SmartFit.Unknown };
        }
        if(build.MinAndroidApi is int api && facts.AndroidApi is int actual && actual>0 && actual<api)return SmartFit.Mismatch;
        if(build.Architectures is { Length: >0 } expected && facts.AndroidAbis is { Length:>0 } actualAbis
            && !actualAbis.Any(a=>expected.Contains(a,StringComparer.OrdinalIgnoreCase)))return SmartFit.Mismatch;
        if(build.MinAndroidApi is int min && (facts.AndroidApi==null || facts.AndroidApi<min))return SmartFit.Unknown;
        if(build.Architectures!=null && (facts.AndroidAbis==null || facts.AndroidAbis.Length==0))return SmartFit.Unknown;
        return build.MinAndroidApi!=null || build.Architectures!=null ? SmartFit.MeetsDeclared : SmartFit.Unknown;
    }
    public static SmartFit Combine(SmartRequirements? declared,SmartReleaseBuild? build,SmartHardwareFacts facts)
    {
        var a=SmartDiagnostics.Assess(declared,facts);var b=AssessBuild(build,facts);
        if(a==SmartFit.Mismatch || b==SmartFit.Mismatch)return SmartFit.Mismatch;
        if(declared!=null && a==SmartFit.Unknown)return SmartFit.Unknown;
        if(build!=null && b==SmartFit.Unknown)return SmartFit.Unknown;
        return a==SmartFit.MeetsDeclared || b==SmartFit.MeetsDeclared?SmartFit.MeetsDeclared:SmartFit.Unknown;
    }
    public static string Describe(SmartRequirements? declared,SmartReleaseBuild? build,SmartHardwareFacts facts,bool pl)
    {
        var label=SmartDiagnostics.FitLabel(Combine(declared,build,facts),pl);
        if(build==null)return label;
        var constraints=build.Package==null?"win-x64":$"API {build.MinAndroidApi}+"+(build.Architectures==null?"":" / "+string.Join(", ",build.Architectures));
        return label+" | "+(pl?"konfiguracja wydania ":"release configuration ")+build.Tag+": "+constraints;
    }
}


public enum SmartRepairAction { None, Update, Reinstall }
public sealed record SmartRepairDecision(SmartRepairAction Action,string Reason);
public static class SmartRepair
{
    // A missing file is a reason to consider reinstalling, not proof of corruption.
    // Unknown registry/path/version, newer installed versions, failed releases and
    // declared mismatch are never eligible for a repair action.
    public static SmartRepairDecision Decide(Version? installed, Version? published, bool? exeFound,
        bool releaseReady,bool badRelease,SmartFit fit,long freeBytes)
    {
        if(installed==null || published==null || exeFound==null)return new(SmartRepairAction.None,"unknown");
        if(installed>published)return new(SmartRepairAction.None,"downgrade");
        if(badRelease)return new(SmartRepairAction.None,"bad-release");
        if(!releaseReady)return new(SmartRepairAction.None,"release-unavailable");
        if(fit==SmartFit.Mismatch)return new(SmartRepairAction.None,"hardware-mismatch");
        if(freeBytes<0)return new(SmartRepairAction.None,"storage-unknown");
        if(freeBytes<512L*1024*1024)return new(SmartRepairAction.None,"storage-low");
        if(installed<published)return new(SmartRepairAction.Update,"update");
        return exeFound==false?new(SmartRepairAction.Reinstall,"missing-exe"):new(SmartRepairAction.None,"no-obvious-issue");
    }
    public static bool InstalledVersionConfirmed(int? exitCode,Version? expected,Version? detected) =>
        exitCode==0 && expected!=null && detected!=null && detected>=expected;
    public static bool RepairConfirmed(int? exitCode,Version? expected,Version? detected,bool? exeFound) =>
        exitCode==0 && expected!=null && detected==expected && exeFound==true;
}
