using Paker.Intelligence;
using System.Text;
using Paker.Core.Assistant;

namespace Paker.Assistant.Catalogue;

public sealed record CatalogEntry(string Id, string Name, string? Installed, string? Latest, bool NeedsUpdate);
public sealed record CatalogWords(string Find, string Updates, string ReadOnly, string NoData, string NoMatch, string NoUpdates, string Versions, string Found)
{
    private static readonly Dictionary<string, CatalogWords> All = new(StringComparer.Ordinal)
    {
        ["pl"] = new("szukaj", "aktualizacje", "Odczyt ostatniego stanu katalogu; bez instalowania.", "Brak danych katalogu.", "Brak wyników.", "Brak znanych aktualizacji w dostępnych danych.", "Wersja zainstalowana / wykryta", "Znaleziono"),
        ["en"] = new("find", "updates", "Read-only snapshot of the catalogue; no installation.", "No catalogue data.", "No matches.", "No known updates in the available data.", "Installed / detected version", "Found"),
        ["de"] = new("suchen", "updates", "Katalogstand nur lesen; keine Installation.", "Keine Katalogdaten.", "Keine Treffer.", "Keine bekannten Updates in den verfügbaren Daten.", "Installierte / erkannte Version", "Gefunden"),
        ["fr"] = new("chercher", "mises à jour", "État du catalogue en lecture seule ; sans installation.", "Aucune donnée du catalogue.", "Aucun résultat.", "Aucune mise à jour connue dans les données disponibles.", "Version installée / détectée", "Résultats"),
        ["es"] = new("buscar", "actualizaciones", "Consulta del estado del catálogo; sin instalación.", "Sin datos del catálogo.", "Sin resultados.", "No hay actualizaciones conocidas en los datos disponibles.", "Versión instalada / detectada", "Resultados"),
        ["it"] = new("cerca", "aggiornamenti", "Consultazione del catalogo; nessuna installazione.", "Nessun dato del catalogo.", "Nessun risultato.", "Nessun aggiornamento noto nei dati disponibili.", "Versione installata / rilevata", "Risultati"),
        ["pt"] = new("procurar", "atualizações", "Consulta do catálogo; sem instalação.", "Sem dados do catálogo.", "Sem resultados.", "Sem atualizações conhecidas nos dados disponíveis.", "Versão instalada / detetada", "Resultados"),
        ["nl"] = new("zoeken", "updates", "Catalogus alleen lezen; geen installatie.", "Geen catalogusgegevens.", "Geen resultaten.", "Geen bekende updates in de beschikbare gegevens.", "Geïnstalleerde / gedetecteerde versie", "Gevonden"),
        ["cs"] = new("hledat", "aktualizace", "Pouze čtení stavu katalogu; bez instalace.", "Žádná data katalogu.", "Žádné výsledky.", "V dostupných datech nejsou známé aktualizace.", "Nainstalovaná / zjištěná verze", "Nalezeno"),
        ["sk"] = new("hľadať", "aktualizácie", "Len čítanie stavu katalógu; bez inštalácie.", "Žiadne údaje katalógu.", "Žiadne výsledky.", "V dostupných údajoch nie sú známe aktualizácie.", "Nainštalovaná / zistená verzia", "Nájdené"),
        ["uk"] = new("пошук", "оновлення", "Лише читання стану каталогу; без установлення.", "Немає даних каталогу.", "Немає результатів.", "У доступних даних немає відомих оновлень.", "Встановлена / виявлена версія", "Знайдено"),
        ["ru"] = new("поиск", "обновления", "Только чтение состояния каталога; без установки.", "Нет данных каталога.", "Нет результатов.", "В доступных данных нет известных обновлений.", "Установленная / обнаруженная версия", "Найдено"),
        ["tr"] = new("ara", "güncellemeler", "Katalog durumunu yalnızca oku; kurulum yok.", "Katalog verisi yok.", "Sonuç yok.", "Mevcut verilerde bilinen güncelleme yok.", "Yüklü / algılanan sürüm", "Bulundu"),
        ["zh"] = new("搜索", "更新", "只读取目录快照；不安装软件。", "无目录数据。", "没有匹配项。", "现有数据中没有已知更新。", "已安装 / 检测到的版本", "找到"),
    };
    public static CatalogWords For(string code) => All.TryGetValue(code, out var row) ? row : All["en"];
    public static IEnumerable<string> Languages => All.Keys;
}

public sealed class CatalogAssistant
{
    private readonly string _locale;
    private readonly CatalogEntry[] _entries;
    private readonly bool _loaded;
    private readonly AssistantController _controller;
    private readonly CatalogWords _words;
    private readonly AssistantWords _common;
    private readonly SmartApp[] _smartApps;
    private readonly string[] _profiles;
    public const int ContractVersion = 1;
    private string RecommendWord => _locale == "pl" ? "rekomendacje" : "recommendations";
    private bool Pl => _locale == "pl";

    public CatalogAssistant(string locale, IEnumerable<CatalogEntry> entries, bool loaded, IEnumerable<SmartApp>? smartApps = null, IEnumerable<string>? profiles = null)
    {
        _locale = AssistantWords.IsSupported(locale) ? locale : "en";
        _entries = entries.ToArray();
        _loaded = loaded;
        _smartApps = loaded ? (smartApps ?? Array.Empty<SmartApp>()).Select(a => a with { Capabilities = a.Capabilities?.ToArray() }).ToArray() : Array.Empty<SmartApp>();
        _profiles = (profiles ?? Array.Empty<string>()).Where(id => IntelligenceEngine.Profiles.Any(p => p.Id == id)).Distinct(StringComparer.Ordinal).ToArray();
        _words = CatalogWords.For(_locale);
        _common = AssistantWords.For(_locale);
        var modes = new HashSet<AssistantMode> { AssistantMode.Advisor, AssistantMode.Guide, AssistantMode.Executor };
        AssistantCapability Cap(string id, string phrase) => new(id, AssistantRisk.Read, modes,
            new Dictionary<string, IReadOnlyList<string>> { [_locale] = new[] { phrase } });
        _controller = new AssistantController(new[] { Cap("catalog.help", _common.Help), Cap("catalog.find", _words.Find),
            Cap("catalog.updates", _words.Updates), Cap("catalog.recommend", RecommendWord) }, () => 0, id => id is "catalog.help" or "catalog.find" or "catalog.updates" or "catalog.recommend");
    }
    public string Help => _words.ReadOnly + "\n\n" + _common.Help + "\n" + _words.Find + ": Paker\n" + _words.Updates + "\n" + RecommendWord;
    public string ConnectState => Paker.Assistant.Connect.ConnectStatus.Describe(_locale, _entries, _loaded);
    public void SetMode(AssistantMode mode) => _controller.SetMode(mode);
    public string Run(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length > 256 || input.Any(char.IsControl)) return _common.Unknown;
        var parts = input.Split(':', 2);
        var decision = _controller.Prepare(parts[0], _locale);
        if (decision.Status != AssistantStatus.Ready || decision.Plan is null) return _common.Unknown;
        var id = decision.Plan.ActionId;
        if ((id == "catalog.find" && (parts.Length != 2 || parts[1].Trim().Length is < 1 or > 128))
            || (id != "catalog.find" && parts.Length != 1))
        { _controller.Cancel(); return _common.Unknown; }
        if (_controller.Consume(decision.Plan.Id).Status != AssistantStatus.Accepted) return _common.Unknown;
        if (id == "catalog.help") return Help;
        if (!_loaded) return _words.NoData;
        if (id == "catalog.recommend") return Recommend();
        CatalogEntry[] results;
        try
        {
            var query = id == "catalog.find" ? parts[1].Trim().Normalize(NormalizationForm.FormKC) : "";
            results = (id == "catalog.find"
                ? _entries.Where(e => e.Name.Normalize(NormalizationForm.FormKC).Contains(query, StringComparison.OrdinalIgnoreCase)
                    || e.Id.Contains(query, StringComparison.OrdinalIgnoreCase))
                : _entries.Where(e => e.NeedsUpdate)).ToArray();
        }
        catch (ArgumentException) { return _common.Unknown; }
        if (results.Length == 0) return id == "catalog.find" ? _words.NoMatch : _words.NoUpdates;
        return _words.ReadOnly + "\n" + _words.Found + ": " + results.Length + "\n" + _words.Versions + " (— = ?)" + "\n\n"
            + string.Join("\n", results.Take(20).Select(e => Safe(e.Name) + "  |  " + Safe(e.Installed ?? "—") + " / " + Safe(e.Latest ?? "—")))
            + (results.Length > 20 ? "\n… (20 / " + results.Length + ")" : "");
    }
    private string Recommend()
    {
        if (_profiles.Length == 0) return Pl ? "Najpierw wybierz profile w Smart Scan." : "Select profiles in Smart Scan first.";
        var recs = IntelligenceEngine.Recommend(_smartApps, _profiles, Array.Empty<string>());
        var missing = IntelligenceEngine.Unfilled(_smartApps, _profiles, Array.Empty<string>());
        string label = Pl ? "Dopasowania tylko z kopii katalogu; bez skanowania innych aplikacji i bez instalacji." : "Matches from catalogue snapshot only; no external app scan or installation.";
        var lines = recs.Take(20).Select(r => Safe(r.App.Title) + " — " + Safe(IntelligenceEngine.ProfileCapabilityLabels(r.App, _profiles, Pl)));
        return label + "\n\n" + (recs.Length == 0 ? (Pl ? "Brak dopasowań." : "No matches.") : string.Join("\n", lines))
            + "\n\n" + (Pl ? "Brak dostępnego instalatora lub dopasowania: " : "No available installer or match: ") + string.Join(", ", missing.Select(n => IntelligenceEngine.Label(n, Pl)));
    }
    private static string Safe(string value) => string.Concat(value.Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).Take(160));
}
