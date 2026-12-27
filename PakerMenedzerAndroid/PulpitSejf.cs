using Android.App;
using Android.Content;
using Paker.Desktop;

namespace PakerMenedzer.Droid;

/// <summary>Otwarty Sejf: najwyżej jeden naraz i tylko wtedy, gdy widać jego zawartość. Klucz znika z pamięci po zamknięciu; metody woła się z wątku okna.</summary>
internal sealed class PulpitSejf
{
    public static readonly int[] Choices = { 1, 5, 15, 60 };
    private readonly VaultDesk desk; private readonly ISharedPreferences prefs; private readonly List<(PulpitVault Vault, (string Id, byte[] Data)? Draft)> leaving = new();
    private DateTime used; private int busy; private bool finishing;

    public PulpitVault? Current { get; private set; }
    public int Minutes { get => prefs.GetInt("sejf-minuty", 5) is var m && Choices.Contains(m) ? m : 5; set => prefs.Edit()!.PutInt("sejf-minuty", value)!.Apply(); }
    /// <summary>Niezapisany tekst z edytora; Sejf zapisze go przy zamykaniu.</summary>
    public Func<(string Id, byte[] Data)?>? Draft { get; set; }
    /// <summary>Sejf się zamknął; true = sam, po bezczynności albo zgaszeniu ekranu.</summary>
    public event Action<bool>? Closed;
    /// <summary>W Sejfie zmieniły się pliki, np. zapisane w innej aplikacji.</summary>
    public event Action? Changed;
    public event Action<Exception>? Failed;

    /// <param name="folder">prywatny folder na kopie otwarte w innych aplikacjach, poza Pulpitem i kopią zapasową</param>
    public PulpitSejf(string folder, ISharedPreferences prefs)
    {
        this.prefs = prefs; desk = new VaultDesk(folder);
        // pełne 128 MB tylko wtedy, gdy telefon ma spory zapas; inaczej to samo liczymy wolniej, w 32 albo 16 MB
        VaultCrypto.Stride = bytes =>
        {
            var m = new ActivityManager.MemoryInfo(); (Application.Context.GetSystemService(Context.ActivityService) as ActivityManager)?.GetMemoryInfo(m);
            long free = m.LowMemory ? 0 : m.AvailMem - m.Threshold; return free > bytes * 4 ? 1 : free > bytes ? 4 : 8;
        };
    }

    public void Touch() => used = DateTime.UtcNow;
    private int Outside => Current is { } v ? desk.Count(v.Id) : 0;

    public void Enter(PulpitVault v)
    {
        Close(); Current = v; Touch(); _ = Watch(v);
    }

    private async Task Watch(PulpitVault v)
    {
        while (Current == v)
        {
            await Save(v); if (Current != v) return;
            Check(); await Task.Delay(3000);
        }
    }

    private async Task Save(PulpitVault v)
    {
        if (desk.Count(v.Id) == 0) return;
        try { var (saved, _) = await Run(() => desk.Save(v)); if (saved > 0 && Current == v) { Touch(); Changed?.Invoke(); } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Zamyka Sejf po bezczynności. Gdy jego plik jest otwarty w innej aplikacji, czekamy co najmniej godzinę, żeby nie przerwać pisania.</summary>
    public void Check()
    {
        if (Current is not { } v || busy > 0) return;
        if (!Directory.Exists(v.Dir) || DateTime.UtcNow - used >= TimeSpan.FromMinutes(Outside > 0 ? Math.Max(60, Minutes) : Minutes)) Close(true);
    }

    public void ScreenOff() { if (Outside == 0) Close(true); }

    /// <summary>Praca w tle; Sejf nie wyczyści klucza przed jej końcem.</summary>
    public async Task<T> Run<T>(Func<T> work)
    {
        busy++; Touch(); try { return await Task.Run(work); } finally { busy--; Touch(); _ = Finish(); }
    }
    public Task Run(Action work) => Run(() => { work(); return true; });
    public Task<string> OpenOutside(PulpitVault v, string id) => Run(() => desk.Open(v, id));

    public void Close(bool alone = false)
    {
        if (Current is not { } v) return;
        leaving.Add((v, Draft?.Invoke())); Draft = null; Current = null; Closed?.Invoke(alone); _ = Finish();
    }

    private async Task Finish()
    {
        if (busy > 0 || finishing) return;
        finishing = true;
        try
        {
            while (leaving.Count > 0 && busy == 0)
            {
                var (v, draft) = leaving[0]; leaving.RemoveAt(0);
                try { await Task.Run(() => { if (draft is { } d) v.Replace(d.Id, new MemoryStream(d.Data), DateTime.UtcNow); if (desk.Count(v.Id) > 0) desk.Close(v); }); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Failed?.Invoke(e); }
                finally { v.Dispose(); }
            }
        }
        finally { finishing = false; }
    }

    /// <summary>Zgaszenie ekranu.</summary>
    internal sealed class Screen : BroadcastReceiver
    {
        private readonly Action off; public Screen(Action off) => this.off = off;
        public override void OnReceive(Context? context, Intent? intent) { if (intent?.Action == Intent.ActionScreenOff) off(); }
    }
}
