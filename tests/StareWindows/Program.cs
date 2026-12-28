using System.Net;
using System.Reflection;
using System.Text.Json;
using PakerMenedzer;

/// <summary>Udaje starszy Windows: każdy program z katalogu dostaje swój plik „windows-old” (i ten plik jest w wydaniu) albo nie daje się zainstalować.</summary>
public static class StareWindowsTest
{
    public static async Task<int> Main(string[] args)
    {
        var json = File.ReadAllText(args[0]); int bad = 0, count = 0;
        void Check(bool ok, string what) { if (!ok) { bad++; Console.WriteLine("ŹLE: " + what); } }
        var expected = new Dictionary<string, string>();
        using (var doc = JsonDocument.Parse(json))
            foreach (var a in doc.RootElement.GetProperty("apps").EnumerateArray())
                expected[a.GetProperty("id").GetString()!] = a.TryGetProperty("downloads", out var d) && d.TryGetProperty("windows-old", out var f) ? f.GetString()! : "";
        var type = typeof(CatalogStore);
        var parse = type.GetMethod("Parse", BindingFlags.NonPublic | BindingFlags.Static)!; var filter = type.GetMethod("Filter", BindingFlags.NonPublic | BindingFlags.Static)!;
        var catalog = (Catalog)parse.Invoke(null, new object[] { json })!;
        foreach (var a in catalog.Apps) CatalogStore.ForOldWindows(a);
        catalog = (Catalog)filter.Invoke(null, new object[] { catalog })!; // to samo sito co w programie
        var shown = catalog.Apps.ToDictionary(a => a.Id);
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        foreach (var (id, file) in expected)
        {
            shown.TryGetValue(id, out var a);
            if (file.Length == 0) { Check(a == null || a.PinnedBeta || a.NoInstall, id + ": bez pliku dla starszych Windows, a daje się zainstalować: " + a?.DownloadTemplate); continue; }
            Check(a != null, id + ": zniknął z listy"); if (a == null) continue;
            Check(a.DownloadTemplate == file && a.DownloadExtension == ".exe" && !a.NoInstall, $"{id}: wybrany plik „{a.DownloadTemplate}” zamiast „{file}”");
            using var r = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{a.Repo}/releases/latest/download/{file}"));
            var hop = r.Headers.Location; Check(r.StatusCode == HttpStatusCode.Found && hop != null, id + ": brak najnowszego wydania");
            if (hop != null) { using var r2 = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, hop)); Check(r2.StatusCode == HttpStatusCode.Found, $"{id}: w najnowszym wydaniu nie ma pliku {file} ({(int)r2.StatusCode})"); }
            count++; Console.WriteLine($"{id} → {a.DownloadTemplate}");
        }
        Check(count > 0, "żaden program nie ma pliku dla starszych Windows");
        Console.WriteLine(bad == 0 ? $"Starsze Windows: {count} programów OK" : $"Błędów: {bad}"); return bad == 0 ? 0 : 1;
    }
}
