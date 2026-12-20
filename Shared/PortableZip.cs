using System.IO.Compression;
using System.Text.Json;

namespace Paker.Security;

/// <summary>Per-user, side-by-side installation of the reviewed Termo portable archive.</summary>
public static class PortableZip
{
    private const long MaxExpanded = 2L * 1024 * 1024 * 1024;
    private const int MaxEntries = 15000;
    private const string ExeRelative = "TermoS040/TermoS040.exe";
    private const string Pointer = "current.json";
    public sealed record State(string Tag, string Folder);
    public sealed record InstalledPortable(string Tag, string Executable);

    private static void NoLinks(string path)
    {
        for (string? p = Path.GetFullPath(path); p != null; p = Path.GetDirectoryName(p))
        {
            try
            {
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Reparse point in portable path.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    private static bool IsFolder(string? value) =>
        Guid.TryParseExact(value, "N", out var guid) && value == guid.ToString("N");

    public static InstalledPortable? Find(string root)
    {
        try
        {
            var pointer = Path.Combine(root, Pointer);
            NoLinks(pointer);
            if (!File.Exists(pointer) || new FileInfo(pointer).Length > 4096) return null;
            var state = JsonSerializer.Deserialize<State>(File.ReadAllText(pointer));
            if (state == null || !ReleaseIntegrity.IsTag(state.Tag) || !IsFolder(state.Folder)) return null;
            var exe = Path.Combine(root, state.Folder, ExeRelative);
            NoLinks(exe);
            return File.Exists(exe) ? new InstalledPortable(state.Tag, exe) : null;
        }
        catch { return null; }
    }

    private static bool SafeComponent(string value)
    {
        if (value.Length is < 1 or > 200 || value is "." or ".." || value.EndsWith('.') || value.EndsWith(' ')) return false;
        if (value.Any(c => c < 32 || "<>:\"|?*/\\".Contains(c))) return false;
        var stem = value.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") return false;
        if (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) &&
            ("123456789¹²³".Contains(stem[3]))) return false;
        return true;
    }

    private static void Extract(string archive, string destination)
    {
        using var zip = ZipFile.OpenRead(archive);
        if (zip.Entries.Count is < 1 or > MaxEntries) throw new InvalidDataException("Invalid ZIP entry count.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        var verifiedExe = false;
        foreach (var entry in zip.Entries)
        {
            var raw = entry.FullName.Replace('\\', '/');
            var isDirectory = raw.EndsWith('/');
            var path = isDirectory ? raw[..^1] : raw;
            var pieces = path.Split('/');
            if (pieces.Length > 40 || path.Length > 500 || pieces.Any(p => !SafeComponent(p)) ||
                !string.Equals(pieces[0], "TermoS040", StringComparison.Ordinal))
                throw new InvalidDataException("Unexpected or unsafe ZIP path.");
            var unixType = (entry.ExternalAttributes >> 16) & 0xF000;
            if ((entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 ||
                (unixType != 0 && unixType != (isDirectory ? 0x4000 : 0x8000)))
                throw new InvalidDataException("ZIP links and special files are not allowed.");
            if (!seen.Add(path)) throw new InvalidDataException("Duplicate ZIP path.");
            if (entry.Length < 0 || entry.Length > MaxExpanded - total) throw new InvalidDataException("ZIP expanded size exceeds limit.");
            total += entry.Length;
            var output = Path.Combine(destination, Path.Combine(pieces));
            NoLinks(output);
            if (isDirectory)
            {
                if (entry.Length != 0) throw new InvalidDataException("Invalid directory entry.");
                Directory.CreateDirectory(output);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            using (var input = entry.Open())
            using (var file = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[65536];
                long written = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) != 0)
                {
                    if (read > entry.Length - written) throw new InvalidDataException("ZIP entry length mismatch.");
                    file.Write(buffer, 0, read);
                    written += read;
                }
                if (written != entry.Length) throw new InvalidDataException("Truncated ZIP entry.");
            }
            // Preserve Internet-zone provenance. Never suppress SmartScreen or endpoint protection.
            if (OperatingSystem.IsWindows())
                File.WriteAllText(output + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
            if (path == ExeRelative) verifiedExe = entry.Length > 0;
        }
        if (!verifiedExe) throw new InvalidDataException("Expected Termo executable missing.");
    }

    public static void Install(string archive, string root, string tag)
    {
        if (!ReleaseIntegrity.IsTag(tag)) throw new InvalidDataException("Invalid version tag.");
        NoLinks(root);
        Directory.CreateDirectory(root);
        var folder = Guid.NewGuid().ToString("N");
        var destination = Path.Combine(root, folder);
        var pointer = Path.Combine(root, Pointer);
        var temporary = Path.Combine(root, folder + ".json");
        bool committed = false;
        try
        {
            NoLinks(pointer);
            Directory.CreateDirectory(destination);
            Extract(archive, destination);
            File.WriteAllText(temporary, JsonSerializer.Serialize(new State(tag, folder)));
            File.Move(temporary, pointer, overwrite: true);
            committed = true;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
            if (!committed && Directory.Exists(destination))
            {
                NoLinks(destination);
                Directory.Delete(destination, recursive: true);
            }
        }
    }

    private static void CheckTree(string root)
    {
        NoLinks(root);
        foreach (var entry in Directory.EnumerateFileSystemEntries(root))
        {
            NoLinks(entry);
            if (Directory.Exists(entry)) CheckTree(entry);
        }
    }

    public static void Remove(string root)
    {
        NoLinks(root);
        if (!Directory.Exists(root)) return;
        // Never follow junctions/symlinks into user folders.
        CheckTree(root);
        Directory.Delete(root, recursive: true);
    }
}
