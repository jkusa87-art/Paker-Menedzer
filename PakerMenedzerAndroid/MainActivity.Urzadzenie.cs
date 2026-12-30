using Android.App;
using Android.Views;
using Android.Widget;

namespace PakerMenedzer.Droid;

/// <summary>Krótka lista na telewizorze i w radiu samochodowym oraz wybór typu urządzenia.</summary>
public partial class MainActivity
{
    private const string ShortCategory = "#short";
    private bool _showAll;

    private string[] DeviceList(string kind) => _cat.Devices != null && _cat.Devices.TryGetValue(kind, out var ids) && ids != null ? ids : Array.Empty<string>();
    private bool HasShortList => DeviceList(Urzadzenie.Current(this)).Length > 0;
    private bool ShortList => !_showAll && HasShortList;

    private bool IsInstalled(AppEntry a) => a.Id == "security"
        ? Installer.InstalledVersionCode(this, Paker.Security.SecurityAndroidBeta.Package) != null
        : _installed.TryGetValue(a.Id, out var v) && v != null;

    /// <summary>Pełna lista: wszystko poza programami zrobionymi tylko na telewizor. Zainstalowany program zawsze zostaje, żeby dostawał aktualizacje.</summary>
    private bool Offered(AppEntry a) => _showAll || Urzadzenie.Current(this) != Urzadzenie.Phone || !DeviceList("notPhone").Contains(a.Id) || IsInstalled(a);

    private List<Category> ShortTabs()
    {
        var name = _cat.Categories.Count > 0 ? new Dictionary<string, string>() : null;
        if (name != null) name[L.Lang] = Urzadzenie.Name(Urzadzenie.Current(this));
        var tabs = new List<Category> { new() { Id = ShortCategory, Name = name ?? new() } };
        tabs.AddRange(_cat.Categories.Where(c => _cat.Apps.Any(a => a.Category == c.Id) && _cat.Apps.Where(a => a.Category == c.Id).All(a => a.Game != null)));
        return tabs;
    }

    private List<AppEntry> ShortApps()
    {
        var order = DeviceList(Urzadzenie.Current(this)).ToList();
        return _cat.Apps.Where(a => a.Game == null && (order.Contains(a.Id) || IsInstalled(a)))
            .OrderBy(a => order.IndexOf(a.Id) is var i && i < 0 ? int.MaxValue : i).ToList();
    }

    private void AddListSwitch()
    {
        if (!HasShortList || _query.Length > 0) return;
        _list.AddView(Ui.Btn(this, L.S(_showAll ? "showShort" : "showAll"), false, () =>
        {
            _showAll = !_showAll; _tab = "";
            RenderFromTop();
        }), Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 4, 10, 4, 4, this));
    }

    private void SetDevice(string code)
    {
        Urzadzenie.Setting = code; Urzadzenie.Asked = true;
        _showAll = false; _tab = "";
        RenderFromTop();
    }

    /// <summary>Nowa lista od góry. Ramka pilota przechodzi na grupę przed przebudową: inaczej wróciłaby na dół listy, a ekran pojechałby za nią.</summary>
    private void RenderFromTop()
    {
        BuildTabs();
        if (Window?.DecorView is { IsInTouchMode: false }) SelectedTab()?.RequestFocus();
        Render(); _scroll.ScrollTo(0, 0);
    }

    private (string, (string, string)[], string, Action<string>) DeviceChoice() =>
        (L.S("device"), new[] { ("auto", L.S("deviceAuto", Urzadzenie.Name(Urzadzenie.Detect(this).Kind))) }
            .Concat(Urzadzenie.All.Select(k => (k, Urzadzenie.Name(k)))).ToArray(), Urzadzenie.Setting, SetDevice);

    /// <summary>Jedno pytanie, tylko gdy program sam nie jest pewny (radio albo przystawka udająca tablet).</summary>
    private void AskDevice()
    {
        if (Urzadzenie.Asked || Urzadzenie.Setting != "auto" || Urzadzenie.Detect(this).Sure || IsFinishing || IsDestroyed) return;
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Ui.Dp(this, 22), Ui.Dp(this, 6), Ui.Dp(this, 22), Ui.Dp(this, 18));
        box.AddView(Ui.Label(this, L.S("deviceHint"), 14, Ui.Muted), Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 0, 0, 8, this));
        AlertDialog? dialog = null;
        foreach (var kind in new[] { Urzadzenie.Car, Urzadzenie.Tv, Urzadzenie.Phone })
            box.AddView(Ui.Btn(this, Urzadzenie.Name(kind), false, () => { dialog?.Dismiss(); SetDevice(kind); }), Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 6, 0, 0, this));
        var scroll = new ScrollView(this) { DefaultFocusHighlightEnabled = false }; scroll.AddView(box);
        dialog = new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetTitle(L.S("deviceAsk"))!.SetView(scroll)!.Create()!;
        dialog.CancelEvent += (_, _) => Urzadzenie.Asked = true;
        dialog.Show();
        PakerPilot.Attach(dialog.Window);
    }
}
