using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using Paker.Desktop;

namespace PakerMenedzer.Droid;

/// <summary>PIN na wejście: ekran z klawiszami, wygodny też dla pilota.</summary>
public sealed partial class PulpitActivity
{
    private View? lockView; private string typed = "";

    /// <summary>Zasłania Pulpit, gdy jest zablokowany, i odsłania po podaniu PIN-u. Baner na dole zostaje.</summary>
    private void Shield()
    {
        if (root == null) return;
        HideSheet(); bool on = link.Locked; root.SetBackgroundColor(on ? Ui.Bg : Color.Transparent); if (lockView != null) { root.RemoveView(lockView); lockView = null; }
        for (int i = 0; i < root.ChildCount - 1; i++) root.GetChildAt(i)!.Visibility = on ? ViewStates.Gone : ViewStates.Visible;
        Private(Window, link.Pin.On || V != null); if (!on) return;
        CloseWindows(); typed = ""; lockView = PinView(); root.AddView(lockView, 0, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
    }

    private Action<string>? press;

    private View PinView()
    {
        var box = new LinearLayout(this) { Orientation = side ? Orientation.Horizontal : Orientation.Vertical }; box.SetGravity(GravityFlags.Center); box.SetPadding(D(16), D(16), D(16), D(16));
        var info = new LinearLayout(this) { Orientation = Orientation.Vertical }; info.SetGravity(GravityFlags.CenterHorizontal); var head = Ui.Label(this, L.Pick("Pulpit jest zablokowany", "The desktop is locked"), 20, Ui.Ink, true); head.Gravity = GravityFlags.Center; info.AddView(head);
        var dots = Ui.Label(this, "", 30, Ui.Accent, true); dots.Gravity = GravityFlags.Center; dots.SetMinHeight(D(52)); info.AddView(dots, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        var status = Ui.Label(this, L.Pick("Wpisz PIN i zatwierdź.", "Enter the PIN and confirm."), 14, Ui.Muted); status.Gravity = GravityFlags.Center; status.SetMinLines(2); info.AddView(status);
        bool busy = false;
        async void Check()
        {
            if (busy || typed.Length == 0) return;
            busy = true; var pin = typed; typed = ""; bool good = await Task.Run(() => link.Pin.Check(pin, DateTime.UtcNow)); busy = false; if (IsDestroyed) return;
            if (good) { link.Locked = false; Shield(); Fill(); Reload(); if (told is { } t) { told = null; PhotosDone(t.Text, t.Retry); } if (!Window!.DecorView.IsInTouchMode) { if (HasBoard) boardBox.RequestFocus(); else view.RequestFocus(); } return; }
            dots.Text = ""; var wait = link.Pin.Wait(DateTime.UtcNow); status.SetTextColor(Ui.Notice);
            status.Text = wait > TimeSpan.Zero ? L.Pick("Za dużo prób. Poczekaj {0} s.", "Too many attempts. Wait {0} s.").Replace("{0}", Math.Ceiling(wait.TotalSeconds).ToString("0")) : L.Pick("Nieprawidłowy PIN.", "Wrong PIN.");
        }
        press = k =>
        {
            if (busy) return;
            if (k == "ok") { Check(); return; }
            if (k == "back") { if (typed.Length > 0) typed = typed[..^1]; } else if (typed.Length < 12) typed += k;
            dots.Text = new string('●', typed.Length);
        };
        var keys = new LinearLayout(this) { Orientation = Orientation.Vertical }; int size = side ? 54 : 68; View? first = null;
        foreach (var line in new[] { "123", "456", "789", "<0>" })
        {
            var row = new LinearLayout(this);
            foreach (var c in line)
            {
                var key = c == '<' ? "back" : c == '>' ? "ok" : c.ToString(); var b = Ui.Btn(this, c == '<' ? "⌫" : c == '>' ? "✓" : key, c == '>', () => press?.Invoke(key)); b.SetTextSize(Android.Util.ComplexUnitType.Sp, 22); b.SetPadding(0, 0, 0, 0);
                b.ContentDescription = c == '<' ? L.Pick("Usuń cyfrę", "Delete digit") : c == '>' ? L.Pick("Odblokuj", "Unlock") : key; first ??= b; row.AddView(b, Ui.Lp(D(size + 10), D(size), 0, 5, 5, 5, 5, this));
            }
            keys.AddView(row);
        }
        var help = Ui.Label(this, L.Pick("Nie pamiętam PIN-u", "I forgot the PIN"), 14, Ui.Muted); help.Gravity = GravityFlags.Center; help.SetPadding(D(12), D(12), D(12), D(12)); help.Clickable = true; help.Focusable = true;
        help.Click += (_, _) => Show(Dialog().SetMessage(L.Pick("PIN usuniesz tylko razem z danymi Menedżera: Ustawienia Androida → Aplikacje → Menedżer Paker → Pamięć → Wyczyść dane. Znikną wtedy pliki Pulpitu z tego urządzenia. Zostaną te zapisane na Dysku Google i wrócą po ponownym połączeniu.", "The PIN can only be removed together with the manager’s data: Android Settings → Apps → Paker Manager → Storage → Clear data. The desktop files then disappear from this device. Those saved on Google Drive stay and return once you connect again."))!.SetPositiveButton(L.S("ok"), (_, _) => { })!);
        info.AddView(help);
        if (side) { box.AddView(info, new LinearLayout.LayoutParams(D(300), ViewGroup.LayoutParams.WrapContent)); box.AddView(keys, Ui.Lp(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, 0, 24, 0, 0, 0, this)); }
        else { box.AddView(info, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)); box.AddView(keys, Ui.Lp(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, 0, 0, 12, 0, 0, this)); }
        var scroll = new ScrollView(this) { FillViewport = true }; scroll.SetBackgroundColor(Ui.Bg); scroll.AddView(box, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)); scroll.Post(() => { if (Window?.DecorView.IsInTouchMode == false) first?.RequestFocus(); });
        return scroll;
    }

    /// <summary>Cyfry z pilota albo klawiatury na ekranie blokady.</summary>
    private bool PinKey(KeyEvent e)
    {
        string? k = e.KeyCode is >= Keycode.Num0 and <= Keycode.Num9 ? ((int)(e.KeyCode - Keycode.Num0)).ToString() : e.KeyCode is >= Keycode.Numpad0 and <= Keycode.Numpad9 ? ((int)(e.KeyCode - Keycode.Numpad0)).ToString()
            : e.KeyCode == Keycode.Del ? "back" : e.KeyCode is Keycode.Enter or Keycode.NumpadEnter ? "ok" : null;
        if (k == null) return e.KeyCode is Keycode.Menu or Keycode.Settings;
        if (e.Action == KeyEventActions.Down && e.RepeatCount == 0) press?.Invoke(k);
        return true;
    }

    private void PinMenu()
    {
        if (!link.Pin.On) { SetPin(); return; }
        Menu(L.Pick("PIN na wejście", "Entry PIN"), (L.Pick("Zablokuj Pulpit", "Lock the desktop"), link.LockNow), (L.Pick("Zmień PIN", "Change PIN") + "…", SetPin),
            (L.Pick("Wyłącz PIN", "Turn off PIN"), () => { try { link.Pin.Clear(); Private(Window, V != null); Say(L.Pick("PIN wyłączony.", "PIN turned off.")); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); } }));
    }

    private void SetPin() => Form(L.Pick("PIN na wejście", "Entry PIN"), L.Pick("PIN zasłania Pulpit przed innymi osobami, które używają tego urządzenia. Nie szyfruje plików. Ważne pliki trzymaj w Sejfie.", "The PIN hides the desktop from other people who use this device. It does not encrypt files. Keep important files in the vault."),
        new[] { (L.Pick("PIN (4–12 cyfr)", "PIN (4–12 digits)"), true, true), (L.Pick("Powtórz PIN", "Repeat PIN"), true, true) }, L.Pick("Ustaw PIN", "Set PIN"), async t =>
        {
            if (!PulpitPin.Valid(t[0])) return L.Pick("PIN musi mieć od 4 do 12 cyfr.", "The PIN must have 4 to 12 digits."); if (t[0] != t[1]) return L.Pick("PIN-y nie są takie same.", "The PINs don’t match.");
            await Task.Run(() => link.Pin.Set(t[0])); Private(Window); Say(L.Pick("PIN ustawiony. Pulpit zapyta o niego przy starcie, po zgaszeniu ekranu i po minucie w innej aplikacji.", "PIN set. The desktop will ask for it at start, after the screen turns off and after a minute in another app.")); return null;
        });
}
