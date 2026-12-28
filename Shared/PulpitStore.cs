using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace Paker.Desktop;

/// <summary>
/// Pliki Pulpitu Paker: zwykły folder na dysku i kosz w ukrytym podfolderze „.kosz”.
/// Skrót do programu to mały plik „id.pakerapp”, dzięki czemu da się go przenosić, wkładać do folderów i wyrzucać jak każdy inny.
/// Żadna operacja zmieniająca pliki nie wychodzi poza ten folder; pliki spoza niego są tylko kopiowane.
/// </summary>
public sealed class PulpitStore
{
    public const string TrashName = ".kosz";
    public const string ShortcutExt = ".pakerapp";
    /// <summary>Skrót do aplikacji zainstalowanej w telefonie. Ma sens tylko na tym urządzeniu, więc nie trafia na Dysk Google.</summary>
    public const string PhoneExt = ".telefon";
    public enum DocKind { Text, Document, Sheet, Slides }
    public sealed record Entry(string Path, string Name, bool IsFolder, string? AppId);
    public sealed record Trashed(string Id, string DataPath, string Name, string From, DateTime Deleted, bool IsFolder, string? AppId)
    {
        /// <summary>Zaszyfrowany kawałek Sejfu odłożony przez synchronizację – w oknie kosza nic by nie mówił.</summary>
        public bool Inner => PulpitVault.IsInside(From);
    }
    private sealed record TrashInfo(string From, DateTime Deleted);

    public string Root { get; }
    private string TrashDir => Path.Combine(Root, TrashName);
    private static readonly StringComparison Cmp = StringComparison.OrdinalIgnoreCase;

    public PulpitStore(string root)
    {
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        Directory.CreateDirectory(Root);
        var trash = Directory.CreateDirectory(TrashDir);
        try { trash.Attributes |= FileAttributes.Hidden; } catch { }
    }

    /// <summary>Czy ścieżka leży w folderze pulpitu (sam folder i kosz się nie liczą).</summary>
    public bool Owns(string path)
    {
        var full = Path.GetFullPath(path);
        return full.StartsWith(Root + Path.DirectorySeparatorChar, Cmp)
            && !full.Equals(TrashDir, Cmp) && !full.StartsWith(TrashDir + Path.DirectorySeparatorChar, Cmp);
    }

    private string Folder(string dir)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir));
        if (!full.Equals(Root, Cmp) && !Owns(full)) throw new IOException("Folder outside the desktop.");
        if (!Directory.Exists(full)) throw new DirectoryNotFoundException(full);
        return full;
    }

    public IReadOnlyList<Entry> List(string dir)
    {
        var result = new List<Entry>();
        foreach (var item in new DirectoryInfo(Folder(dir)).EnumerateFileSystemInfos())
        {
            if (item.Name.Equals(TrashName, Cmp) || item.Name.Equals("desktop.ini", Cmp)) continue;
            if ((item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
            result.Add(new Entry(item.FullName, item.Name, item is DirectoryInfo, AppIdOf(item.FullName)));
        }
        return result.OrderBy(e => e.IsFolder ? 0 : 1).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // ───────── nazwy ─────────
    private static readonly char[] Forbidden = "<>:\"/\\|?*".ToCharArray();
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
        { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };

    public static bool ValidName(string name) =>
        name.Length is > 0 and <= 200 && name.Trim() == name && !name.EndsWith('.') && !name.Any(c => c < 32 || Forbidden.Contains(c))
        && !Reserved.Contains(name.Split('.')[0].Trim()) && !name.Equals(TrashName, StringComparison.OrdinalIgnoreCase);

    // Android odróżnia wielkość liter, a Windows i drugi komputer nie: „a.txt” obok „A.txt” by się tam nie zmieściło
    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path)
        || !OperatingSystem.IsWindows() && Path.GetDirectoryName(path) is { } dir && Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any(e => Path.GetFileName(e).Equals(Path.GetFileName(path), Cmp));

    /// <summary>Nazwa z obcego źródła (np. z telefonu) zamieniona na taką, którą przyjmie też Windows.</summary>
    public static string SafeName(string? name)
    {
        var s = new string((name ?? "").Select(c => c < 32 || Forbidden.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.').Trim();
        if (s.Length > 180) { var ext = Path.GetExtension(s); if (ext.Length > 12) ext = ""; s = s[..(180 - ext.Length)].Trim() + ext; }
        return ValidName(s) && !s.StartsWith('.') ? s : ValidName("_" + s) ? "_" + s : "plik";
    }

    /// <summary>Zapisuje nowy plik ze strumienia; niedokończony nie pojawia się na pulpicie.</summary>
    public string Import(Stream data, string dir, string? name)
    {
        dir = Folder(dir); var temp = Path.Combine(TrashDir, "pobierane-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) data.CopyTo(file);
            var path = Free(dir, SafeName(name)); File.Move(temp, path); return path;
        }
        finally { try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    /// <summary>Jak Import, ale pobiera w tle i zna nazwę dopiero po pobraniu. Taki sam plik nie powstaje drugi raz (Same = już tu był).</summary>
    public async Task<(string Path, bool Same)> ImportAsync(Func<Stream, Task> write, string dir, Func<string?> name)
    {
        dir = Folder(dir); var temp = Path.Combine(TrashDir, "pobierane-" + Guid.NewGuid().ToString("N"));
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) await write(file);
            var safe = SafeName(name()); var ext = Path.GetExtension(safe); var stem = safe[..^ext.Length];
            for (int i = 1; ; i++) // także „zdjęcie (2).jpg” z poprzedniego kopiowania
            {
                var old = Path.Combine(dir, i == 1 ? safe : $"{stem} ({i}){ext}"); if (!File.Exists(old)) break;
                if (Equal(old, temp)) return (old, true);
            }
            var path = Free(dir, safe); File.Move(temp, path); return (path, false);
        }
        finally { try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    private static bool Equal(string a, string b)
    {
        try
        {
            if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
            using var x = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); using var y = File.OpenRead(b); using var sha = System.Security.Cryptography.SHA256.Create();
            return sha.ComputeHash(x).AsSpan().SequenceEqual(sha.ComputeHash(y));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Wolna nazwa w folderze: „raport.docx”, potem „raport (2).docx”…</summary>
    public static string Free(string dir, string name, bool folder = false)
    {
        var path = Path.Combine(dir, name);
        if (!Exists(path)) return path;
        var ext = folder ? "" : Path.GetExtension(name);
        var stem = ext.Length == 0 ? name : name[..^ext.Length];
        for (int i = 2; ; i++)
            if (!Exists(path = Path.Combine(dir, $"{stem} ({i}){ext}"))) return path;
    }

    // ───────── tworzenie ─────────
    public string NewFolder(string dir, string name)
    {
        if (!ValidName(name)) throw new IOException("Invalid name.");
        var path = Free(Folder(dir), name, true);
        Directory.CreateDirectory(path);
        return path;
    }

    public static string ExtOf(DocKind kind) => kind switch { DocKind.Document => ".docx", DocKind.Sheet => ".xlsx", DocKind.Slides => ".pptx", _ => ".txt" };

    public string NewDocument(string dir, string name, DocKind kind)
    {
        var ext = ExtOf(kind);
        if (!ValidName(name + ext)) throw new IOException("Invalid name.");
        var path = Free(Folder(dir), name + ext);
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        file.Write(PulpitDocs.Empty(kind));
        return path;
    }

    public string AddShortcut(string dir, string appId)
    {
        if (!ValidId(appId)) throw new IOException("Invalid app id.");
        dir = Folder(dir);
        var path = Path.Combine(dir, appId + ShortcutExt);
        if (!File.Exists(path)) File.WriteAllText(path, JsonSerializer.Serialize(new { app = appId }));
        return path;
    }

    /// <summary>
    /// Pulpit ma ikony tylko zainstalowanych programów: nowo zainstalowany dostaje skrót, chyba że leży już w którymś folderze.
    /// given = programy, które swoją ikonę już dostały (null przy pierwszym razie); usunięta ikona wraca dopiero po ponownej instalacji.
    /// Zwraca nową listę do zapamiętania. Skrótów niezainstalowanych nie usuwa, bo na innym urządzeniu z tym samym Dyskiem mogą być potrzebne.
    /// </summary>
    public List<string> GiveIcons(IEnumerable<string> installed, IReadOnlyCollection<string>? given)
    {
        var now = installed.Where(ValidId).Distinct().ToList(); var fresh = now.Where(id => given?.Contains(id) != true).ToList();
        if (fresh.Count > 0)
        {
            var have = Directory.EnumerateFiles(Root, "*" + ShortcutExt, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })
                .Where(p => given == null || Owns(p)) // za pierwszym razem ikona wyrzucona wcześniej do kosza zostaje w koszu
                .Select(AppIdOf).ToHashSet();
            foreach (var id in fresh) if (!have.Contains(id)) AddShortcut(Root, id);
        }
        return now;
    }

    /// <summary>Skrót do aplikacji z telefonu: „pakiet/okno”. Nazwę pliku można potem zmienić jak każdą inną.</summary>
    public string AddPhone(string dir, string component, string label)
    {
        if (!ValidComponent(component)) throw new IOException("Invalid component.");
        var name = SafeName(label); if (name.Length > 100) name = name[..100].Trim().TrimEnd('.');
        var path = Free(Folder(dir), name + PhoneExt);
        File.WriteAllText(path, JsonSerializer.Serialize(new { android = component }));
        return path;
    }

    private static bool ValidComponent(string c) => c.Length is > 2 and <= 400 && c.Count(x => x == '/') == 1 && c[0] != '/' && c[^1] != '/' && c.All(x => StarszeNet.IsAsciiLetterOrDigit(x) || x is '.' or '_' or '$' or '/' or '-');

    /// <summary>Aplikacja z telefonu, do której prowadzi skrót; null dla innych plików i uszkodzonych skrótów.</summary>
    public static string? PhoneOf(string path)
    {
        if (!path.EndsWith(PhoneExt, Cmp)) return null;
        try
        {
            var file = new FileInfo(path); if (!file.Exists || file.Length > 4096) return null;
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            return json.RootElement.TryGetProperty("android", out var v) && v.GetString() is { } c && ValidComponent(c) ? c : null;
        }
        catch { return null; }
    }

    private static bool ValidId(string id) => id.Length is > 0 and <= 64 && id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');

    /// <summary>Program, do którego prowadzi skrót; null dla zwykłych plików i uszkodzonych skrótów.</summary>
    public static string? AppIdOf(string path)
    {
        if (!path.EndsWith(ShortcutExt, Cmp)) return null;
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > 4096) return null;
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            return json.RootElement.TryGetProperty("app", out var v) && v.GetString() is { } id && ValidId(id) ? id : null;
        }
        catch { return null; }
    }

    // ───────── zmiany ─────────
    public string Rename(string path, string name)
    {
        if (!Owns(path) || !ValidName(name)) throw new IOException("Invalid name.");
        path = Path.GetFullPath(path);
        var target = Path.Combine(Path.GetDirectoryName(path)!, name);
        if (target == path) return path;
        if (Exists(target) && !target.Equals(path, Cmp)) throw new IOException("exists");
        if (Directory.Exists(path))
        {
            // sama zmiana wielkości liter w nazwie folderu wymaga kroku pośredniego
            if (target.Equals(path, Cmp)) { var step = Free(Path.GetDirectoryName(path)!, name + "~", true); Directory.Move(path, step); path = step; }
            Directory.Move(path, target);
        }
        else File.Move(path, target);
        return target;
    }

    private static bool Inside(string folder, string path) => (path + Path.DirectorySeparatorChar).StartsWith(folder + Path.DirectorySeparatorChar, Cmp);

    /// <summary>Przenosi w obrębie pulpitu. Zwraca nową ścieżkę, a gdy nie ma czego przenosić – dotychczasową.</summary>
    public string Move(string path, string dir)
    {
        if (!Owns(path)) throw new IOException("Item outside the desktop.");
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); dir = Folder(dir);
        if (Path.GetDirectoryName(path)!.Equals(dir, Cmp)) return path;
        bool folder = Directory.Exists(path);
        if (folder && Inside(path, dir)) throw new IOException("loop");
        var target = Free(dir, Path.GetFileName(path), folder);
        if (folder) Directory.Move(path, target); else File.Move(path, target);
        return target;
    }

    /// <summary>Kopiuje na pulpit plik lub folder – także spoza pulpitu. Oryginał zostaje nietknięty.</summary>
    public string Copy(string path, string dir)
    {
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); dir = Folder(dir);
        bool folder = Directory.Exists(path);
        if (folder && Inside(path, dir)) throw new IOException("loop");
        var target = Free(dir, Path.GetFileName(path), folder);
        try { if (folder) CopyFolder(path, target); else File.Copy(path, target); }
        catch
        {
            // niedokończona kopia (np. brak miejsca) nie może wyglądać jak pełna
            try { if (Directory.Exists(target)) Directory.Delete(target, true); else File.Delete(target); } catch { }
            throw;
        }
        return target;
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var item in new DirectoryInfo(from).EnumerateFileSystemInfos())
        {
            if ((item.Attributes & FileAttributes.ReparsePoint) != 0 && item is DirectoryInfo) continue; // łącza folderów mogą tworzyć pętlę
            var target = Path.Combine(to, item.Name);
            if (item is DirectoryInfo) CopyFolder(item.FullName, target); else File.Copy(item.FullName, target);
        }
    }

    // ───────── kosz: .kosz/<id>/info.json + .kosz/<id>/dane/<nazwa> ─────────
    public string Trash(string path)
    {
        if (!Owns(path)) throw new IOException("Item outside the desktop.");
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (!Exists(path)) throw new FileNotFoundException(path);
        var id = Guid.NewGuid().ToString("N");
        var box = Path.Combine(TrashDir, id);
        var data = Directory.CreateDirectory(Path.Combine(box, "dane")).FullName;
        try
        {
            File.WriteAllText(Path.Combine(box, "info.json"), JsonSerializer.Serialize(new TrashInfo(Path.GetRelativePath(Root, path), DateTime.UtcNow)));
            var target = Path.Combine(data, Path.GetFileName(path));
            if (Directory.Exists(path)) Directory.Move(path, target); else File.Move(path, target);
        }
        catch
        {
            // plik otwarty w innym programie: zostaje na miejscu, a w koszu nie ma śladu
            try { if (!Directory.EnumerateFileSystemEntries(data).Any()) Directory.Delete(box, true); } catch { }
            throw;
        }
        return id;
    }

    /// <summary>Podmienia plik na inny z tego samego dysku, a dotychczasowy zostawia w koszu jako kopię.</summary>
    public void Replace(string path, string fresh)
    {
        if (!Owns(path)) throw new IOException("Item outside the desktop.");
        path = Path.GetFullPath(path);
        if (!File.Exists(path)) throw new IOException("missing");
        var box = Path.Combine(TrashDir, Guid.NewGuid().ToString("N"));
        var data = Directory.CreateDirectory(Path.Combine(box, "dane")).FullName;
        try
        {
            File.WriteAllText(Path.Combine(box, "info.json"), JsonSerializer.Serialize(new TrashInfo(Path.GetRelativePath(Root, path), DateTime.UtcNow)));
            File.Copy(path, Path.Combine(data, Path.GetFileName(path)));
            File.Move(fresh, path, true);
        }
        catch
        {
            // plik otwarty w innym programie: nic się nie zmieniło, więc kopia w koszu jest zbędna
            try { Unlock(new DirectoryInfo(box)); Directory.Delete(box, true); } catch { }
            throw;
        }
    }

    public IReadOnlyList<Trashed> TrashItems()
    {
        var result = new List<Trashed>();
        if (!Directory.Exists(TrashDir)) return result;
        foreach (var box in Directory.GetDirectories(TrashDir))
        {
            var id = Path.GetFileName(box);
            if (!Guid.TryParseExact(id, "N", out _)) continue;
            try
            {
                var item = Directory.EnumerateFileSystemEntries(Path.Combine(box, "dane")).FirstOrDefault();
                if (item == null) continue;
                TrashInfo? info = null;
                try { info = JsonSerializer.Deserialize<TrashInfo>(File.ReadAllText(Path.Combine(box, "info.json"))); } catch { }
                var name = Path.GetFileName(item);
                result.Add(new Trashed(id, item, name, info?.From ?? name, info?.Deleted ?? Directory.GetCreationTimeUtc(box), Directory.Exists(item), AppIdOf(item)));
            }
            catch (IOException) { }
        }
        return result.OrderByDescending(t => t.Deleted).ToList();
    }

    public bool TrashEmpty => TrashItems().All(t => t.Inner);

    /// <summary>Przywraca w dawne miejsce; gdy folderu już nie ma, tworzy go od nowa.</summary>
    public string Restore(Trashed item)
    {
        // adres z info.json to dane z dysku – wolno wrócić tylko do folderu pulpitu
        var parent = Root;
        try
        {
            var from = Path.GetFullPath(Path.Combine(Root, item.From));
            if (Owns(from)) parent = Path.GetDirectoryName(from)!;
        }
        catch (ArgumentException) { }
        try { Directory.CreateDirectory(parent); } catch (IOException) { parent = Root; }
        var target = Free(parent, item.Name, item.IsFolder);
        if (item.IsFolder) Directory.Move(item.DataPath, target); else File.Move(item.DataPath, target);
        Purge(item.Id);
        return target;
    }

    /// <summary>Usuwa od razu na zawsze, z pominięciem kosza. Tylko dla oryginałów plików zaszyfrowanych właśnie w Sejfie.</summary>
    public void Erase(string path)
    {
        if (!Owns(path)) throw new IOException("Item outside the desktop.");
        if (Directory.Exists(path)) { Unlock(new DirectoryInfo(path)); Directory.Delete(path, true); }
        else { var file = new FileInfo(path); if (file.IsReadOnly) file.IsReadOnly = false; file.Delete(); }
    }

    private static void Unlock(DirectoryInfo dir)
    {
        foreach (var file in dir.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            if (file.IsReadOnly) file.IsReadOnly = false;
    }

    /// <summary>Trwale usuwa jedną pozycję z kosza.</summary>
    public void Purge(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new IOException("Invalid trash id.");
        var box = Path.Combine(TrashDir, id);
        if (!Directory.Exists(box)) return;
        Unlock(new DirectoryInfo(box));
        Directory.Delete(box, true);
    }
}

/// <summary>Puste dokumenty Office w najmniejszej poprawnej postaci.</summary>
public static class PulpitDocs
{
    private const string X = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n";
    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string Main = "application/vnd.openxmlformats-officedocument.";

    public static byte[] Empty(PulpitStore.DocKind kind) => kind switch
    {
        PulpitStore.DocKind.Document => Zip("word/document.xml", Main + "wordprocessingml.document.main+xml",
            ("word/document.xml", "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p/><w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1417\" w:right=\"1417\" w:bottom=\"1417\" w:left=\"1417\" w:header=\"708\" w:footer=\"708\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>", null)),
        PulpitStore.DocKind.Sheet => Zip("xl/workbook.xml", Main + "spreadsheetml.sheet.main+xml",
            ("xl/workbook.xml", $"<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"{Rel}\"><sheets><sheet name=\"1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>", null),
            ("xl/_rels/workbook.xml.rels", Rels(("worksheet", "worksheets/sheet1.xml")), null),
            ("xl/worksheets/sheet1.xml", "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData/></worksheet>", Main + "spreadsheetml.worksheet+xml")),
        PulpitStore.DocKind.Slides => Slides(),
        _ => Array.Empty<byte>(),
    };

    private static string Rels(params (string Type, string Target)[] list) =>
        $"<Relationships xmlns=\"{Pkg}\">" + string.Concat(list.Select((r, i) => $"<Relationship Id=\"rId{i + 1}\" Type=\"{Rel}/{r.Type}\" Target=\"{r.Target}\"/>")) + "</Relationships>";

    private static byte[] Slides()
    {
        const string ns = "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"" + Rel + "\" xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\"";
        const string tree = "<p:cSld><p:spTree><p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr/></p:spTree></p:cSld>";
        const string map = "<p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>";
        string Color(string n, string v) => $"<a:{n}><a:srgbClr val=\"{v}\"/></a:{n}>";
        const string fill = "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>";
        var theme = "<a:theme xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" name=\"Paker\"><a:themeElements><a:clrScheme name=\"Paker\">"
            + Color("dk1", "000000") + Color("lt1", "FFFFFF") + Color("dk2", "0F172A") + Color("lt2", "F1F5F9") + Color("accent1", "F97316") + Color("accent2", "2563EB")
            + Color("accent3", "16A34A") + Color("accent4", "DC2626") + Color("accent5", "7C3AED") + Color("accent6", "0891B2") + Color("hlink", "2563EB") + Color("folHlink", "7C3AED")
            + "</a:clrScheme><a:fontScheme name=\"Paker\"><a:majorFont><a:latin typeface=\"Calibri\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:majorFont><a:minorFont><a:latin typeface=\"Calibri\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:minorFont></a:fontScheme><a:fmtScheme name=\"Paker\"><a:fillStyleLst>"
            + fill + fill + fill + "</a:fillStyleLst><a:lnStyleLst>" + string.Concat(Enumerable.Repeat("<a:ln>" + fill + "</a:ln>", 3))
            + "</a:lnStyleLst><a:effectStyleLst>" + string.Concat(Enumerable.Repeat("<a:effectStyle><a:effectLst/></a:effectStyle>", 3)) + "</a:effectStyleLst><a:bgFillStyleLst>" + fill + fill + fill + "</a:bgFillStyleLst></a:fmtScheme></a:themeElements></a:theme>";
        const string t = Main + "presentationml.";
        return Zip("ppt/presentation.xml", t + "presentation.main+xml",
            ("ppt/presentation.xml", $"<p:presentation {ns}><p:sldMasterIdLst><p:sldMasterId id=\"2147483648\" r:id=\"rId1\"/></p:sldMasterIdLst><p:sldIdLst><p:sldId id=\"256\" r:id=\"rId2\"/></p:sldIdLst><p:sldSz cx=\"12192000\" cy=\"6858000\"/><p:notesSz cx=\"6858000\" cy=\"9144000\"/></p:presentation>", null),
            ("ppt/_rels/presentation.xml.rels", Rels(("slideMaster", "slideMasters/slideMaster1.xml"), ("slide", "slides/slide1.xml"), ("theme", "theme/theme1.xml")), null),
            ("ppt/slides/slide1.xml", $"<p:sld {ns}>{tree}{map}</p:sld>", t + "slide+xml"),
            ("ppt/slides/_rels/slide1.xml.rels", Rels(("slideLayout", "../slideLayouts/slideLayout1.xml")), null),
            ("ppt/slideLayouts/slideLayout1.xml", $"<p:sldLayout {ns} type=\"blank\">{tree}{map}</p:sldLayout>", t + "slideLayout+xml"),
            ("ppt/slideLayouts/_rels/slideLayout1.xml.rels", Rels(("slideMaster", "../slideMasters/slideMaster1.xml")), null),
            ("ppt/slideMasters/slideMaster1.xml", $"<p:sldMaster {ns}>{tree}<p:clrMap bg1=\"lt1\" tx1=\"dk1\" bg2=\"lt2\" tx2=\"dk2\" accent1=\"accent1\" accent2=\"accent2\" accent3=\"accent3\" accent4=\"accent4\" accent5=\"accent5\" accent6=\"accent6\" hlink=\"hlink\" folHlink=\"folHlink\"/><p:sldLayoutIdLst><p:sldLayoutId id=\"2147483649\" r:id=\"rId1\"/></p:sldLayoutIdLst></p:sldMaster>", t + "slideMaster+xml"),
            ("ppt/slideMasters/_rels/slideMaster1.xml.rels", Rels(("slideLayout", "../slideLayouts/slideLayout1.xml"), ("theme", "../theme/theme1.xml")), null),
            ("ppt/theme/theme1.xml", theme, Main + "theme+xml"));
    }

    private static byte[] Zip(string main, string mainType, params (string Path, string Xml, string? Type)[] parts)
    {
        var types = "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
            + $"<Override PartName=\"/{main}\" ContentType=\"{mainType}\"/>" + string.Concat(parts.Where(p => p.Type != null).Select(p => $"<Override PartName=\"/{p.Path}\" ContentType=\"{p.Type}\"/>")) + "</Types>";
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            void Add(string path, string xml) { using var s = zip.CreateEntry(path).Open(); s.Write(new UTF8Encoding(false).GetBytes(X + xml)); }
            Add("[Content_Types].xml", types);
            Add("_rels/.rels", Rels(("officeDocument", main)));
            foreach (var (path, xml, _) in parts) Add(path, xml);
        }
        return memory.ToArray();
    }
}
