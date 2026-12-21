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

    private static string Fold(string s) => new string(s.ToLowerInvariant().Replace('ł','l')
        .Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    public static bool Matches(string query, params string?[] values)
    {
        var haystack = Fold(string.Join(" ", values));
        return Fold(query).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => haystack.Contains(word, StringComparison.Ordinal));
    }
}
