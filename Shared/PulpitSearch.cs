using System.Globalization;
using System.Text;

namespace Paker.Desktop;

/// <summary>Wyszukiwanie po nazwie: bez internetu, bez polskich znaków i bez pilnowania kolejności słów.</summary>
public static class PulpitSearch
{
    public sealed record Hit(string Path, string Name, bool IsFolder);

    public static string Plain(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                result.Append(char.ToLowerInvariant(c) switch { 'ł' => 'l', 'ø' => 'o', 'đ' => 'd', 'ı' => 'i', var x => x });
        return result.ToString();
    }

    public static string[] Words(string query) => Plain(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>0 = nie pasuje; im więcej, tym lepiej: cała nazwa, początek nazwy, początek słowa, środek.</summary>
    public static int Score(string name, string[] words)
    {
        if (words.Length == 0) return 0;
        var plain = Plain(name); int score = 0;
        for (int w = 0; w < words.Length; w++)
        {
            int best = 0;
            for (int at = plain.IndexOf(words[w], StringComparison.Ordinal); at >= 0 && best < 4; at = plain.IndexOf(words[w], at + 1, StringComparison.Ordinal))
                best = Math.Max(best, at == 0 ? 4 : !char.IsLetterOrDigit(plain[at - 1]) ? 3 : 1);
            if (best == 0) return 0;
            score += best * 10;
        }
        var whole = string.Join(' ', words);
        if (plain == whole || System.IO.Path.GetFileNameWithoutExtension(plain) == whole) score += 50;
        return score * 100 - Math.Min(99, plain.Length);
    }

    /// <summary>Nazwy plików i folderów z podanych miejsc. Pomija ukryte, systemowe, łącza i kosz Pulpitu; niedostępny folder nie przerywa całości.</summary>
    public static List<Hit> Index(IEnumerable<string> roots, int limit, CancellationToken ct)
    {
        var result = new List<Hit>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var queue = new Queue<string>();
        foreach (var root in roots) if (Directory.Exists(root) && seen.Add(System.IO.Path.TrimEndingDirectorySeparator(root))) queue.Enqueue(root);
        // wszerz: gdy plików jest za dużo, odpadają te najgłębiej, a nie całe miejsca z końca listy
        while (queue.Count > 0 && result.Count < limit)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                foreach (var item in new DirectoryInfo(queue.Dequeue()).EnumerateFileSystemInfos())
                {
                    if ((item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || item.Name.StartsWith('.') || item.Name.StartsWith("~$") || PulpitVault.IsVault(item.Name)) continue;
                    bool folder = item is DirectoryInfo;
                    if (folder && ((item.Attributes & FileAttributes.ReparsePoint) != 0 || !seen.Add(item.FullName))) continue;
                    result.Add(new Hit(item.FullName, item.Name, folder));
                    if (folder && item.Name is not ("node_modules" or "__pycache__")) queue.Enqueue(item.FullName);
                    if (result.Count >= limit) break;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
        return result;
    }
}
