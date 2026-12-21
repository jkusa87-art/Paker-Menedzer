using Paker.Assistant.Catalogue;
namespace Paker.Assistant.Connect;
public sealed record ConnectWords(string Title,string Unverified,string Listed,string NotListed,string NoData,string NoVersion)
{
    private static readonly Dictionary<string,ConnectWords> All = new(StringComparer.Ordinal)
    {
        ["pl"] = new("Stan Paker Connect", "Katalog nie potwierdza tożsamości instalacji. Brak zaufanego manifestu; połączenie wyłączone.", "W katalogu; wersja zainstalowana", "Nie ma w aktualnym katalogu", "Brak danych katalogu", "Nie wykryto wersji"),
        ["en"] = new("Paker Connect status", "Catalogue does not verify installed identity. No trusted manifest; connection disabled.", "In catalogue; installed version", "Not in current catalogue", "No catalogue data", "Version not detected"),
        ["de"] = new("Paker Connect-Status", "Katalog bestätigt keine Installationsidentität. Kein vertrauenswürdiges Manifest; Verbindung deaktiviert.", "Im Katalog; installierte Version", "Nicht im aktuellen Katalog", "Keine Katalogdaten", "Version nicht erkannt"),
        ["fr"] = new("État Paker Connect", "Le catalogue ne vérifie pas l’identité de l’installation. Aucun manifeste de confiance ; connexion désactivée.", "Dans le catalogue ; version installée", "Absent du catalogue actuel", "Aucune donnée du catalogue", "Version non détectée"),
        ["es"] = new("Estado de Paker Connect", "El catálogo no verifica la identidad instalada. Sin manifiesto de confianza; conexión desactivada.", "En catálogo; versión instalada", "No está en el catálogo actual", "Sin datos del catálogo", "Versión no detectada"),
        ["it"] = new("Stato Paker Connect", "Il catalogo non verifica l’identità installata. Nessun manifesto attendibile; connessione disattivata.", "Nel catalogo; versione installata", "Non nel catalogo attuale", "Nessun dato del catalogo", "Versione non rilevata"),
        ["pt"] = new("Estado Paker Connect", "O catálogo não verifica a identidade instalada. Sem manifesto de confiança; ligação desativada.", "No catálogo; versão instalada", "Fora do catálogo atual", "Sem dados do catálogo", "Versão não detetada"),
        ["nl"] = new("Paker Connect-status", "Catalogus verifieert de installatie-identiteit niet. Geen vertrouwd manifest; verbinding uitgeschakeld.", "In catalogus; geïnstalleerde versie", "Niet in huidige catalogus", "Geen catalogusgegevens", "Versie niet gedetecteerd"),
        ["cs"] = new("Stav Paker Connect", "Katalog neověřuje identitu instalace. Bez důvěryhodného manifestu; spojení vypnuto.", "V katalogu; nainstalovaná verze", "Není v aktuálním katalogu", "Žádná data katalogu", "Verze nezjištěna"),
        ["sk"] = new("Stav Paker Connect", "Katalóg neoveruje identitu inštalácie. Bez dôveryhodného manifestu; spojenie vypnuté.", "V katalógu; nainštalovaná verzia", "Nie je v aktuálnom katalógu", "Žiadne údaje katalógu", "Verzia nezistená"),
        ["uk"] = new("Стан Paker Connect", "Каталог не перевіряє ідентичність установки. Немає довіреного маніфесту; з’єднання вимкнено.", "У каталозі; встановлена версія", "Немає в поточному каталозі", "Немає даних каталогу", "Версію не виявлено"),
        ["ru"] = new("Состояние Paker Connect", "Каталог не проверяет подлинность установки. Нет доверенного манифеста; соединение отключено.", "В каталоге; установленная версия", "Нет в текущем каталоге", "Нет данных каталога", "Версия не обнаружена"),
        ["tr"] = new("Paker Connect durumu", "Katalog kurulum kimliğini doğrulamaz. Güvenilir manifest yok; bağlantı devre dışı.", "Katalogda; yüklü sürüm", "Geçerli katalogda yok", "Katalog verisi yok", "Sürüm algılanmadı"),
        ["zh"] = new("Paker Connect 状态", "目录不验证安装身份。无可信清单，连接已禁用。", "目录中；已安装版本", "当前目录中没有", "无目录数据", "未检测到版本"),
    };
    public static ConnectWords For(string code) => All.TryGetValue(code,out var row)?row:All["en"];
    public static IEnumerable<string> Languages => All.Keys;
}
public static class ConnectStatus
{
    public static string Describe(string locale, IEnumerable<CatalogEntry> entries, bool loaded)
    {
        var words = ConnectWords.For(locale);
        var snapshot = entries.ToArray();
        // Catalog records (even installed version) are NOT proof of peer identity. No executable paths or actions.
        var peers = new[] { ("cleaner-pro","Cleaner Pro"),("system-repair","System Repair"),("security","AI Security") };
        return words.Title+"\n"+words.Unverified+"\n\n"+string.Join("\n",peers.Select(p =>
        {
            var match = snapshot.Where(e => e.Id == p.Item1).Take(2).ToArray();
            if (!loaded || match.Length>1) return p.Item2+" — "+words.NoData;
            if (match.Length==0) return p.Item2+" — "+words.NotListed;
            var v = match[0].Installed;
            return p.Item2+" — "+words.Listed+": "+(v is not null && Version.TryParse(v,out var parsed)?parsed.ToString():words.NoVersion);
        }));
    }
}
