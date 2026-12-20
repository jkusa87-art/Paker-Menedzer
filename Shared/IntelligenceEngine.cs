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
        foreach(var need in needs)
        {
            if (covered.Contains(need)) continue;
            var a = list.Where(a=>!a.Installed && !chosen.Contains(a.Id) && Capabilities(a).Contains(need))
                .OrderByDescending(a=>a.Ready).ThenBy(a=>a.Id, StringComparer.Ordinal).FirstOrDefault();
            if(a == null) continue;
            chosen.Add(a.Id);
            output.Add(new(a, need, a.Ready));
            foreach(var cap in Capabilities(a)) covered.Add(cap);
        }
        return output.ToArray();
    }
    public static string[] Unfilled(IEnumerable<SmartApp> apps, IEnumerable<string> profiles, IEnumerable<string> external)
    {
        var list = apps.ToArray();
        var covered = Covered(list, external);
        covered.UnionWith(list.Where(a=>a.Ready).SelectMany(Capabilities));
        return Needs(profiles).Where(n=>!covered.Contains(n)).ToArray();
    }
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
