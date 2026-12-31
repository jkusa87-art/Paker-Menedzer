using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Widget;
using Paker.Desktop;
using Path = System.IO.Path;

namespace PakerMenedzer.Droid;

/// <summary>Pulpit Paker jako widżet: te same ikony na ekranie telefonu, także na całą stronę. Przy włączonym PIN-ie nie pokazuje niczego.</summary>
[BroadcastReceiver(Name = "io.github.jkusa87art.pakermenedzer.PulpitWidzet", Label = "@string/desk_name", Exported = true)]
[IntentFilter(new[] { "android.appwidget.action.APPWIDGET_UPDATE" })]
[MetaData("android.appwidget.provider", Resource = "@xml/pulpit_widzet")]
public sealed class PulpitWidzet : AppWidgetProvider
{
    internal static ComponentName Me(Context c) => new(c, Java.Lang.Class.FromType(typeof(PulpitWidzet)));
    internal static bool Pinned(Context c) => new PulpitPin(Path.Combine(c.NoBackupFilesDir!.AbsolutePath, "pulpit-pin.json")).On;

    public override void OnUpdate(Context? context, AppWidgetManager? manager, int[]? ids) { if (context != null && manager != null && ids != null) Draw(context, manager, ids); }

    /// <summary>Wybrana tapeta; dawna domyślna „Noc” raz przechodzi na „Paker”.</summary>
    internal static string Wallpaper(ISharedPreferences prefs) { var name = prefs.GetString("tapeta", null) ?? PulpitTapeta.Name; return name == "noc" && !prefs.GetBoolean("tapeta-paker", false) ? PulpitTapeta.Name : name; }
    internal static string Wallpaper(Context c) => Wallpaper(c.GetSharedPreferences("pulpit", FileCreationMode.Private)!);
    /// <summary>Kolor podpisów, gdy motyw wybrano na stałe; przy „Jak w systemie” dobiera go sam telefon (values-night).</summary>
    internal static void Ink(RemoteViews v, params int[] texts) { if (PakerBar.Theme is "dark" or "light") foreach (var id in texts) v.SetTextColor(id, Color.ParseColor(PakerBar.Theme == "dark" ? "#F3F6FB" : "#101828")); }

    /// <summary>Po każdej zmianie na Pulpicie; bez widżetu nic nie robi.</summary>
    internal static void Refresh(Context c)
    {
        try { if (AppWidgetManager.GetInstance(c) is { } m && m.GetAppWidgetIds(Me(c)) is { Length: > 0 } ids) Draw(c, m, ids); }
        catch (Java.Lang.Exception e) { Android.Util.Log.Warn("PAKER", "widget: " + e.Message); } // np. telewizor bez widżetów
    }

    private static PendingIntent Go(Context c, int code, bool add) => PendingIntent.GetActivity(c, code, new Intent(c, typeof(PulpitActivity)).PutExtra("dodaj", add).AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTop | ActivityFlags.SingleTop), PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;

    private static void Draw(Context c, AppWidgetManager m, int[] ids)
    {
        var wall = Wallpaper(c); bool soft = wall == PulpitTapeta.Name; var v = new RemoteViews(c.PackageName, soft ? Resource.Layout.pulpit_widzet_paker : Resource.Layout.pulpit_widzet); bool pin = Pinned(c);
        if (soft) Ink(v, Resource.Id.widzet_tytul, Resource.Id.widzet_dodaj, Resource.Id.widzet_pusto);
        v.SetInt(Resource.Id.widzet_tlo, "setBackgroundResource", wall switch { PulpitTapeta.Name => PakerBar.Theme switch { "dark" => Resource.Drawable.widzet_paker_ciemny, "light" => Resource.Drawable.widzet_paker_jasny, _ => Resource.Drawable.widzet_paker }, "swit" => Resource.Drawable.widzet_swit, "las" => Resource.Drawable.widzet_las, "jasna" => Resource.Drawable.widzet_jasna, _ => Resource.Drawable.widzet_noc });
        v.SetTextViewText(Resource.Id.widzet_tytul, L.Pick("Pulpit Paker", "Paker Desktop")); v.SetContentDescription(Resource.Id.widzet_dodaj, L.Pick("Dodaj", "Add"));
        v.SetTextViewText(Resource.Id.widzet_pusto, pin ? L.Pick("Pulpit chroni PIN. Dotknij, żeby otworzyć.", "The desktop is protected by a PIN. Tap to open it.") : L.Pick("Pusto. Dotknij, żeby coś dodać.", "Nothing here yet. Tap to add something."));
        v.SetOnClickPendingIntent(Resource.Id.widzet_tytul, Go(c, 1, false)); v.SetOnClickPendingIntent(Resource.Id.widzet_dodaj, Go(c, 2, true)); v.SetOnClickPendingIntent(Resource.Id.widzet_pusto, Go(c, pin ? 1 : 2, !pin));
#pragma warning disable CA1422, CS0618
        v.SetRemoteAdapter(Resource.Id.widzet_siatka, new Intent(c, typeof(PulpitWidzetDane)));
#pragma warning restore CA1422, CS0618
        v.SetEmptyView(Resource.Id.widzet_siatka, Resource.Id.widzet_pusto);
        // adres dokłada dopiero dotknięta ikona, dlatego ten jeden musi być zmienny; otwiera tylko nasze niewidoczne okno
        v.SetPendingIntentTemplate(Resource.Id.widzet_siatka, PendingIntent.GetActivity(c, 3, new Intent(c, typeof(PulpitOtworz)), PendingIntentFlags.UpdateCurrent | (OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0)));
        m.UpdateAppWidget(ids, v);
#pragma warning disable CA1422, CS0618
        m.NotifyAppWidgetViewDataChanged(ids, Resource.Id.widzet_siatka);
#pragma warning restore CA1422, CS0618
    }
}

[Service(Name = "io.github.jkusa87art.pakermenedzer.PulpitWidzetDane", Permission = "android.permission.BIND_REMOTEVIEWS", Exported = false)]
public sealed class PulpitWidzetDane : RemoteViewsService
{
    public override IRemoteViewsFactory? OnGetViewFactory(Intent? intent) => new Icons(ApplicationContext!);

    private sealed class Icons : Java.Lang.Object, IRemoteViewsFactory
    {
        private readonly Context c; private List<(PulpitStore.Entry Entry, AppEntry? App, string? Phone)> list = new();
        public Icons(Context c) { this.c = c; }
        public int Count => list.Count;
        public bool HasStableIds => false;
        public RemoteViews? LoadingView => null;
        public int ViewTypeCount => 1;
        public long GetItemId(int position) => position;
        public void OnCreate() { }
        public void OnDestroy() { }

        public void OnDataSetChanged()
        {
            try
            {
                if (PulpitWidzet.Pinned(c)) { list = new(); return; }
                var store = new PulpitStore(Path.Combine(c.FilesDir!.AbsolutePath, "Pulpit")); var catalog = MainActivity.Loaded ?? CatalogStore.Saved(c);
                list = PulpitKolejnosc.Sort(".", store.List(store.Root).Select(e => (e, e.AppId is { } id ? catalog.Apps.FirstOrDefault(a => a.Id == id) : null, PulpitStore.PhoneOf(e.Path)))
                    .Where(i => i.Item2 != null ? Installer.IsHere(c, i.Item2) : !i.e.Name.EndsWith(PulpitStore.ShortcutExt, StringComparison.OrdinalIgnoreCase)), i => i.e.Name);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { Android.Util.Log.Warn("PAKER", "widget: " + e.Message); }
        }

        public RemoteViews? GetViewAt(int position)
        {
            var now = list; if (position >= now.Count) return null;
            var (e, app, phone) = now[position]; bool soft = PulpitWidzet.Wallpaper(c) == PulpitTapeta.Name; var v = new RemoteViews(c.PackageName, soft ? Resource.Layout.pulpit_widzet_ikona_paker : Resource.Layout.pulpit_widzet_ikona); int size = Math.Min(Ui.Dp(c, 48), 192); Bitmap? icon = null;
            try
            {
                icon = app != null ? MainActivity.FetchWebIcon(c, app).GetAwaiter().GetResult() : phone != null ? PulpitTelefon.Icon(c, phone, size) : null;
                if (icon == null && app == null && phone == null) lock (typeof(PulpitWidzetDane)) icon = PulpitVault.IsVault(e.Name) ? PulpitRys.Vault(size) : e.IsFolder ? PulpitRys.Folder(size) : PulpitActivity.IsPicture(e.Name) && PulpitActivity.Small(e.Path, size) is { } small ? small : PulpitRys.FileIcon(Path.GetExtension(e.Name), size);
            }
            catch (Exception x) when (x is IOException or Java.Lang.Exception) { }
            if (icon != null) v.SetImageViewBitmap(Resource.Id.widzet_obraz, icon); else v.SetImageViewResource(Resource.Id.widzet_obraz, Resource.Mipmap.appicon);
            if (soft) PulpitWidzet.Ink(v, Resource.Id.widzet_nazwa); v.SetTextViewText(Resource.Id.widzet_nazwa, app is { } a ? PulpitTapeta.Short(a.Title) : PulpitActivity.NameShown(e.Name)); v.SetOnClickFillInIntent(Resource.Id.widzet_ikona, new Intent().PutExtra("co", e.Name)); return v;
        }
    }
}

/// <summary>Dotknięcie ikony w widżecie: aplikację otwiera od razu, plik i folder na Pulpicie.</summary>
[Activity(Name = "io.github.jkusa87art.pakermenedzer.PulpitOtworz", Exported = false, Theme = "@android:style/Theme.NoDisplay", ExcludeFromRecents = true, NoHistory = true, TaskAffinity = "")]
public sealed class PulpitOtworz : Activity
{
    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        var desk = new Intent(this, typeof(PulpitActivity)).AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        if (Intent?.GetStringExtra("co") is { } name && PulpitStore.ValidName(name) && !PulpitWidzet.Pinned(this))
        {
            var path = Path.Combine(FilesDir!.AbsolutePath, "Pulpit", name);
            if (PulpitStore.PhoneOf(path) is { } phone && PulpitTelefon.Launch(this, phone)) { Finish(); return; }
            if (PulpitStore.AppIdOf(path) is { } id && (MainActivity.Loaded ?? CatalogStore.Saved(this)).Apps.FirstOrDefault(a => a.Id == id) is { } app)
            {
                if (app.Game != null) { StartActivity(new Intent(this, typeof(GameActivity)).PutExtra("game", app.Game).AddFlags(ActivityFlags.NewTask)); Finish(); return; }
                if (app.Android != null && Installer.InstalledVersion(this, app.Android.Package) != null && Installer.Launch(this, app.Android.Package)) { Finish(); return; }
            }
            desk.PutExtra("co", name);
        }
        StartActivity(desk); Finish();
    }
}
