using System.Runtime.InteropServices;
using Paker.Security;

namespace PakerMenedzer;

/// <summary>Ordinary shell links, scoped to the current user's desktop.</summary>
public static class DesktopShortcuts
{
    private const string MarkerPrefix = "Paker Manager shortcut: ";
    private static string Marker(string id) => MarkerPrefix + id;
    private static bool Same(string? a, string? b) =>
        !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static void Release(object? obj)
    {
        if (obj != null && Marshal.IsComObject(obj)) Marshal.FinalReleaseComObject(obj);
    }

    private static string[] Links(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return Array.Empty<string>();
        return Directory.GetFiles(folder, "*.lnk", SearchOption.TopDirectoryOnly);
    }

    private static (string Target, string Arguments, string Description)? Read(object shell, string path)
    {
        object? obj = null;
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return null;
            obj = ((dynamic)shell).CreateShortcut(path);
            dynamic link = obj;
            return ((string)link.TargetPath, (string)link.Arguments, (string)link.Description);
        }
        catch { return null; }
        finally { Release(obj); }
    }

    private static void Write(object shell, string path, string target, string marker)
    {
        // Stage the link before moving it into place; do not overwrite existing files.
        var temp = Path.Combine(Path.GetDirectoryName(path)!, Guid.NewGuid().ToString("N") + ".lnk");
        object? obj = null;
        try
        {
            obj = ((dynamic)shell).CreateShortcut(temp);
            dynamic link = obj;
            link.TargetPath = target;
            link.WorkingDirectory = Path.GetDirectoryName(target)!;
            link.Description = marker;
            link.Save();
            File.Move(temp, path);
        }
        finally { Release(obj); if (File.Exists(temp)) File.Delete(temp); }
    }

    private static string Name(string name, string id)
    {
        var safe = new string(name.Where(c => !char.IsControl(c) && !Path.GetInvalidFileNameChars().Contains(c)).Take(100).ToArray()).Trim().TrimEnd('.');
        var stem = safe.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (safe.Length == 0 || stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
            (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && "123456789¹²³".Contains(stem[3])))
            safe = "Paker - " + id;
        return safe;
    }

    // Only call after successful installation and verification of the registered executable.
    // The optional old target is used to update links owned by the Manager if the install path changed.
    // create: true tylko przy pierwszej instalacji. Przy aktualizacji i naprawie skrót usunięty przez użytkownika nie wraca.
    public static void Ensure(string id, string name, string target, string? oldTarget,
        string? desktop = null, string? commonDesktop = null, bool create = true)
    {
        if (!ReleaseIntegrity.IsId(id) || !Path.IsPathFullyQualified(target) ||
            !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(target))
            throw new IOException("Invalid shortcut target.");
        desktop ??= Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        commonDesktop ??= Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        if (!Directory.Exists(desktop)) throw new IOException("Desktop not available.");
        object? obj = null;
        try
        {
            obj = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
            dynamic shell = obj;
            var userLinks = Links(desktop);
            var commonLinks = Links(commonDesktop);
            // Do not touch third-party/installer links, even if they have the same display name.
            foreach (var path in userLinks.Concat(commonLinks))
            {
                var info = Read(obj, path);
                if (info != null && Same(info.Value.Target, target) && string.IsNullOrEmpty(info.Value.Arguments)) return;
            }
            foreach (var path in userLinks)
            {
                var info = Read(obj, path);
                if (info == null || info.Value.Description != Marker(id) || !Same(info.Value.Target, oldTarget) ||
                    !string.IsNullOrEmpty(info.Value.Arguments)) continue;
                object? owned = null;
                try
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) continue;
                    owned = shell.CreateShortcut(path);
                    dynamic link = owned;
                    link.TargetPath = target;
                    link.WorkingDirectory = Path.GetDirectoryName(target)!;
                    link.Save();
                    return;
                }
                finally { Release(owned); }
            }

            if (!create) return;
            var display = Name(name, id);
            for (int i = 0; i < 100; i++)
            {
                var suffix = i == 0 ? "" : i == 1 ? " (" + id + ")" : " (" + id + " " + i + ")";
                var path = Path.Combine(desktop, display + suffix + ".lnk");
                if (File.Exists(path) || Directory.Exists(path) ||
                    commonLinks.Any(p => Same(Path.GetFileName(p), Path.GetFileName(path)))) continue;
                Write(obj, path, target, Marker(id));
                return;
            }
            throw new IOException("No free shortcut filename.");
        }
        finally { Release(obj); }
    }

    /// <summary>Po zmianie nazwy programu podpisuje na nowo skrót utworzony przez Menedżera. Nazwy nadanej przez użytkownika nie rusza.</summary>
    public static bool RenameOwned(string id, string name, IEnumerable<string> formerNames, string? desktop = null)
    {
        desktop ??= Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var former = formerNames.Select(n => Name(n, id)).ToArray();
        var next = Path.Combine(desktop, Name(name, id) + ".lnk");
        var links = Links(desktop).Where(p => former.Any(n => Same(n, Path.GetFileNameWithoutExtension(p)))).ToArray();
        if (links.Length == 0 || File.Exists(next) || Directory.Exists(next)) return false;
        object? obj = null;
        try
        {
            obj = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
            foreach (var path in links)
            {
                if (Read(obj, path)?.Description != Marker(id)) continue;
                File.Move(path, next);
                return true;
            }
            return false;
        }
        finally { Release(obj); }
    }

    /// <summary>Usuwa skróty utworzone przez Menedżera, których program już nie istnieje (np. odinstalowany z Panelu sterowania).</summary>
    public static int RemoveDead(string? desktop = null)
    {
        desktop ??= Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        object? obj = null;
        int removed = 0;
        try
        {
            obj = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
            foreach (var path in Links(desktop))
            {
                var info = Read(obj, path);
                if (info == null || !info.Value.Description.StartsWith(MarkerPrefix, StringComparison.Ordinal) ||
                    !ReleaseIntegrity.IsId(info.Value.Description[MarkerPrefix.Length..])) continue;
                var target = info.Value.Target;
                if (!Path.IsPathFullyQualified(target) || File.Exists(target)) continue;
                // odłączony dysk to nie odinstalowany program
                if (!Directory.Exists(Path.GetPathRoot(target))) continue;
                try { File.Delete(path); removed++; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
        finally { Release(obj); }
        return removed;
    }

    public static void RemoveOwned(string id, string target, string? desktop = null)
    {
        desktop ??= Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        object? obj = null;
        try
        {
            obj = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
            foreach (var path in Links(desktop))
            {
                var info = Read(obj, path);
                if (info != null && info.Value.Description == Marker(id) &&
                    Same(info.Value.Target, target) && string.IsNullOrEmpty(info.Value.Arguments) &&
                    (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
                    File.Delete(path);
            }
        }
        finally { Release(obj); }
    }
}
