using System.Globalization;
using System.Text;

namespace Paker;

public static class CatalogFilter
{
    private static readonly Dictionary<string, (string Search, string Empty)> Text = new()
    {
        ["pl"] = ("Szukaj programu…", "Brak wyników. Spróbuj innej nazwy."),
        ["en"] = ("Search apps…", "No matches. Try another name."),
        ["de"] = ("Programme suchen…", "Keine Treffer."),
        ["fr"] = ("Rechercher…", "Aucun résultat."),
        ["es"] = ("Buscar programas…", "Sin resultados."),
        ["it"] = ("Cerca programmi…", "Nessun risultato."),
        ["pt"] = ("Pesquisar…", "Sem resultados."),
        ["nl"] = ("Apps zoeken…", "Geen resultaten."),
        ["cs"] = ("Hledat…", "Žádné výsledky."),
        ["sk"] = ("Hľadať…", "Žiadne výsledky."),
        ["uk"] = ("Пошук програм…", "Нічого не знайдено."),
        ["ru"] = ("Поиск программ…", "Ничего не найдено."),
        ["tr"] = ("Uygulama ara…", "Sonuç yok."),
        ["zh"] = ("搜索应用…", "没有结果"),
    };
    public static string Label(string lang) => Text.GetValueOrDefault(lang, Text["en"]).Item1;
    public static string Empty(string lang) => Text.GetValueOrDefault(lang, Text["en"]).Item2;

    /// <summary>Program widziany przez wyszukiwarkę: nazwa, słowa kluczowe (co można nim zrobić) i opis.</summary>
    public readonly record struct Card(string Title, string Keywords, string Text);

    // słowa, które ludzie dopisują do pytania, a które niczego nie zawężają
    private static readonly HashSet<string> Filler = new(StringComparer.Ordinal)
        { "do", "na", "z", "ze", "w", "we", "i", "o", "od", "dla", "jak", "chce", "program", "programy", "aplikacja", "mi", "moj", "to", "the", "a", "an", "of", "for", "how", "my", "app" };

    /// <summary>
    /// Programy pasujące do pytania, najlepsze na początku. Najpierw dosłownie; dopiero gdy nic nie ma,
    /// także inna końcówka słowa („skanować”) i drobna literówka („scaner”).
    /// </summary>
    public static List<T> Find<T>(string query, IEnumerable<T> items, Func<T, Card> card)
    {
        var words = Fold(query).Split(new[] { ' ', ',', '.', '?', '!' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => !Filler.Contains(w))) words = words.Where(w => !Filler.Contains(w)).ToArray();
        if (words.Length == 0) return new();
        var cards = items.Select(i => { var c = card(i); return (Item: i, Title: Fold(c.Title), Keys: Fold(c.Keywords), Text: Fold(c.Text)); }).ToList();
        List<T> Best(Func<string, string, string, string, int> score) => cards
            .Select(c => { var s = words.Select(w => score(w, c.Title, c.Keys, c.Text)).ToList(); return (c.Item, Score: s.Contains(0) ? 0 : s.Sum()); })
            .Where(c => c.Score > 0).OrderByDescending(c => c.Score).Select(c => c.Item).ToList(); // sortowanie zachowuje kolejność katalogu
        var exact = Best((w, title, keys, text) => Math.Max(Math.Max(At(title, w) * 4, At(keys, w) * 3), At(text, w)));
        return exact.Count > 0 ? exact : Best((w, title, keys, text) => Math.Max(Math.Max(At(title, w) * 4, At(keys, w) * 3), Math.Max(At(text, w), Like(title, w) ? 8 : Like(keys, w) ? 6 : 0)));
    }

    private static bool Like(string text, string word) => text.Split(Breaks, StringSplitOptions.RemoveEmptyEntries).Any(k => Near(word, k));

    private static readonly char[] Breaks = { ' ', '-', '/', '.', ',', ':', '(', ')' };

    /// <summary>3 = od początku słowa, 1 = w środku, 0 = brak.</summary>
    private static int At(string text, string word)
    {
        int best = 0;
        for (int i = text.IndexOf(word, StringComparison.Ordinal); i >= 0; i = text.IndexOf(word, i + 1, StringComparison.Ordinal))
        {
            if (i == 0 || !char.IsLetterOrDigit(text[i - 1])) return 3;
            best = 1;
        }
        return best;
    }

    /// <summary>Słowo z pytania (a) i z katalogu (b): to samo z inną końcówką albo z literówką (jedną, a w długim słowie dwiema).</summary>
    public static bool Near(string a, string b)
    {
        int shorter = Math.Min(a.Length, b.Length), longer = Math.Max(a.Length, b.Length), same = 0;
        if (b.Length >= 3 && a.Length > b.Length && a.Length - b.Length <= 2 && a.StartsWith(b, StringComparison.Ordinal)) return true; // „pdfy”, „wordem”
        if (shorter < 5) return false;
        while (same < shorter && a[same] == b[same]) same++;
        if (longer - same <= 4 && same >= Math.Max(5, (shorter * 7 + 9) / 10)) return true;
        int allowed = shorter >= 9 ? 2 : 1;
        return longer - shorter <= allowed && Typos(a, b) <= allowed;
    }

    /// <summary>Ile liter trzeba zmienić, dodać, usunąć albo zamienić miejscami.</summary>
    private static int Typos(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
            {
                d[i, j] = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }

    private static string Fold(string s) => new string(s.ToLowerInvariant().Replace('ł','l')
        .Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    public static bool Matches(string query, params string?[] values)
    {
        var haystack = Fold(string.Join(" ", values));
        return Fold(query).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => haystack.Contains(word, StringComparison.Ordinal));
    }
}
