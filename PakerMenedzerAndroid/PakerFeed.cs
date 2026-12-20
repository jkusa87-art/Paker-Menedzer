// Paker – lista i grafiki banerów z jednego miejsca (banners.json na stronie). GPL-3.0, (C) 2026 jkusa87-art
// Najpierw to, co jest w pamięci (bez internetu lista wbudowana), w tle świeża kopia. Bez danych o użytkowniku.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using Paker.Security;
using System.Text.Json;
using System.Threading.Tasks;

namespace PakerMenedzer.Droid;

internal static class PakerFeed
{
    public const string Site = "https://jkusa87-art.github.io/";

    public sealed class Item
    {
        public string Id = "", Title = "", Pl = "", En = "", Url = Site, Icon = "", Image = "", Play = "";
        /// <summary>Nazwa i hasło w 14 językach (pl, en, de…), gdy lista je podaje.</summary>
        public Dictionary<string, string> Titles = new(), Texts = new();
        public string TitleFor(string lang) => Titles.TryGetValue(lang, out var s) && s.Length > 0 ? s : Titles.TryGetValue("en", out s) && s.Length > 0 ? s : Title;
        public string TextFor(string lang) => Texts.TryGetValue(lang, out var s) && s.Length > 0 ? s : lang == "pl" ? Pl : En;
    }

    /// <summary>Pozycje z zapisanej listy; null = listy jeszcze nie ma, pusta = baner wyłączony.</summary>
    public static List<Item>? Cached(string dir, string platform, string me)
    {
        try { return Parse(File.ReadAllText(Path.Combine(dir, "banners.json")), platform, me); }
        catch { return null; }
    }

    public static byte[]? CachedFile(string dir, string path)
    {
        try
        {
            var file = Path.Combine(dir, Name(path));
            return path.Length > 0 && File.Exists(file) ? File.ReadAllBytes(file) : null;
        }
        catch { return null; }
    }

    /// <summary>Pobiera listę i jej grafiki; true, gdy się udało.</summary>
    public static async Task<bool> Refresh(string dir, string platform, string me)
    {
        try
        {
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 300_000 };
            var json = await http.GetStringAsync(Site + "banners.json").ConfigureAwait(false);
            var items = Parse(json, platform, me);
            if (items == null) return false;
            Directory.CreateDirectory(dir);
            foreach (var path in items.SelectMany(i => new[] { i.Icon, i.Image }).Where(p => p.Length > 0).Distinct().Take(40))
            {
                try
                {
                    if (!SafeLinks.IsPublisherImage(Site + path)) continue;
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    using var response = await http.GetAsync(Site + path, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    var bytes = await ReleaseIntegrity.ReadBoundedAsync(response.Content, 300_000, timeout.Token).ConfigureAwait(false);
                    if (SafeLinks.IsImagePayload(response.Content.Headers.ContentType?.MediaType, bytes))
                        File.WriteAllBytes(Path.Combine(dir, Name(path)), bytes);
                }
                catch { }
            }
            File.WriteAllText(Path.Combine(dir, "banners.json"), json);
            return true;
        }
        catch { return false; }
    }

    // nazwa pliku w pamięci podręcznej – bez katalogów, żeby lista nie mogła pisać poza nią
    private static string Name(string path) => new string(path.Select(c => char.IsLetterOrDigit(c) || c == '.' || c == '-' ? c : '_').ToArray());

    private static List<Item>? Parse(string json, string platform, string me)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("banners", out var list) || list.ValueKind != JsonValueKind.Array) return null;
        var result = new List<Item>();
        foreach (var b in list.EnumerateArray())
        {
            if (b.ValueKind != JsonValueKind.Object) continue;
            string S(JsonElement e, string key) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            var id = S(b, "id");
            if (id.Length > 0 && id == me) continue;
            if (b.TryGetProperty("platforms", out var p) && p.ValueKind == JsonValueKind.Array
                && !p.EnumerateArray().Any(x => x.ValueKind == JsonValueKind.String && x.GetString() == platform)) continue;
            var item = new Item { Id = id, Title = S(b, "title"), Icon = Own(S(b, "icon")), Image = Own(S(b, "image")) };
            Dictionary<string, string> All(JsonElement e)
            {
                var d = new Dictionary<string, string>();
                if (e.ValueKind == JsonValueKind.Object)
                    foreach (var x in e.EnumerateObject()) if (x.Value.ValueKind == JsonValueKind.String) d[x.Name] = x.Value.GetString()!;
                return d;
            }
            if (b.TryGetProperty("titles", out var tt)) item.Titles = All(tt);
            if (b.TryGetProperty("text", out var t))
            {
                item.Texts = All(t);
                item.Pl = t.ValueKind == JsonValueKind.String ? t.GetString()! : S(t, "pl");
                item.En = t.ValueKind == JsonValueKind.String ? item.Pl : S(t, "en");
            }
            var url = S(b, "url");
            if (url.StartsWith("https://", StringComparison.Ordinal)) item.Url = url;
            var play = S(b, "play");
            if (play.StartsWith("https://", StringComparison.Ordinal)) item.Play = play;
            result.Add(item);
        }
        return result;
    }

    // obrazki tylko z naszej strony: ścieżka względem niej
    private static string Own(string url)
    {
        if (url.StartsWith(Site, StringComparison.Ordinal)) url = url.Substring(Site.Length);
        var path = url.TrimStart('/');
        return SafeLinks.IsPublisherImage(Site + path) ? path : "";
    }
}
