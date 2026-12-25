using Android.App;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;

namespace PakerMenedzer.Droid;

/// <summary>Pilot telewizora – wspólna obsługa dla programów Paker z oknem budowanym w kodzie (odpowiednik PakerPilot.kt i paker-pilot.js).
/// Rysuje pomarańczową ramkę wokół zaznaczonego elementu i pilnuje, żeby strzałki zawsze miały dokąd przejść.</summary>
internal static class PakerPilot
{
    private const int RingId = 0x7E50414B;

    public static bool IsArrow(Keycode k) => k is Keycode.DpadUp or Keycode.DpadDown or Keycode.DpadLeft or Keycode.DpadRight;

    /// <summary>Wywołać raz dla okna (Activity.Window albo Dialog.Window) po ustawieniu zawartości.</summary>
    public static void Attach(Window? window)
    {
        if (window?.DecorView is not ViewGroup decor || decor.GetTag(RingId) != null) return;
        float d = decor.Resources!.DisplayMetrics!.Density;
        var ring = new GradientDrawable();
        ring.SetCornerRadius(12 * d); ring.SetColor(Color.Transparent); ring.SetStroke((int)(3 * d), Color.ParseColor("#F97316"));
        ring.SetBounds(0, 0, 0, 0);
        var gap = new GradientDrawable(); // biały odstęp: ramkę widać też na pomarańczowym przycisku
        gap.SetCornerRadius(10 * d); gap.SetColor(Color.Transparent); gap.SetStroke((int)(2 * d), Color.White); gap.SetBounds(0, 0, 0, 0);
        decor.SetTag(RingId, new Java.Lang.Boolean(true));
        decor.Overlay!.Add(ring); decor.Overlay!.Add(gap);
        var was = new Rect();
        decor.ViewTreeObserver!.PreDraw += (_, e) =>
        {
            e.Handled = true;
            var now = new Rect();
            var v = decor.FindFocus();
            if (v is AbsListView list && list.SelectedView is { } row) v = row;
            if (v != null && !decor.IsInTouchMode && v.IsShown && v is not Android.Webkit.WebView && !Whole(decor, v))
            {
                v.GetDrawingRect(now);
                try { decor.OffsetDescendantRectToMyCoords(v, now); now.Inset((int)(-3 * d), (int)(-3 * d)); } catch (Java.Lang.IllegalArgumentException) { now.SetEmpty(); }
            }
            if (now.Equals(was)) return;
            was.Set(now); ring.Bounds = now; var inner = new Rect(now); if (!now.IsEmpty) inner.Inset((int)(3 * d), (int)(3 * d)); gap.Bounds = inner; decor.Invalidate();
        };
        Prepare(decor);
    }

    /// <summary>Z Activity.DispatchKeyEvent: true = klawisz obsłużony.</summary>
    public static bool Key(Activity a, KeyEvent e, View? first = null)
    {
        if (e.Action != KeyEventActions.Down || !IsArrow(e.KeyCode) || a.Window?.DecorView is not ViewGroup decor) return false;
        Prepare(decor);
        var v = decor.FindFocus();
        if (v != null && v.IsShown && !Whole(decor, v)) return false;
        if (v is Android.Webkit.WebView) return false;
        var to = first is { IsShown: true } ? first : First(decor);
        return to != null && to.RequestFocus();
    }

    /// <summary>Zaznaczone całe tło nie ma sąsiadów, więc strzałki by nie działały.</summary>
    private static bool Whole(ViewGroup decor, View v) => v == decor || (v is ViewGroup and not AbsListView and not Android.Webkit.WebView && (long)v.Width * v.Height > (long)decor.Width * decor.Height * 6 / 10);

    private static View? First(ViewGroup g)
    {
        for (int i = 0; i < g.ChildCount; i++)
        {
            var c = g.GetChildAt(i);
            if (c == null || c.Visibility != ViewStates.Visible) continue;
            if (c.Focusable && c.Enabled && c is not EditText && c is not ScrollView && c is not HorizontalScrollView && (c is not ViewGroup || c.Clickable || c is AbsListView)) return c;
            if (c is ViewGroup inner && First(inner) is { } found) return found;
        }
        return null;
    }

    /// <summary>Każdy przycisk da się zaznaczyć, a klikalna karta nie zasłania przycisków, które ma w środku.</summary>
    private static bool Prepare(View v)
    {
        bool inside = false;
        if (v is ViewGroup g && v is not AbsListView && v is not Android.Webkit.WebView)
            for (int i = 0; i < g.ChildCount; i++) if (g.GetChildAt(i) is { } c && Prepare(c)) inside = true;
        if (v is ViewGroup and not AbsListView && inside) { if (v.Clickable && v.Focusable) v.Focusable = false; return true; }
        if (v.Clickable && v.Enabled && !v.Focusable && v.Visibility == ViewStates.Visible) v.Focusable = true;
        return v.Focusable && v.Clickable;
    }

    /// <summary>Przebudowa listy zabiera zaznaczenie; po niej wraca ono w to samo miejsce.</summary>
    public static void Keep(ViewGroup box, Action rebuild)
    {
        var path = new List<int>();
        var v = box.IsInTouchMode ? null : box.FindFocus();
        for (var x = v; x != null && x != box; x = x.Parent as View) path.Insert(0, (x.Parent as ViewGroup)?.IndexOfChild(x) ?? 0);
        rebuild();
        if (v == null || v == box || path.Count == 0) return;
        Prepare(box);
        View at = box;
        foreach (var i in path) { if (at is not ViewGroup g || g.ChildCount == 0) break; at = g.GetChildAt(Math.Min(i, g.ChildCount - 1))!; }
        for (View? x = at; x != null; x = x == box ? null : x.Parent as View)
        {
            var to = x.Focusable && x.Clickable && x.Enabled ? x : x is ViewGroup g ? First(g) : null;
            if (to != null && to.RequestFocus()) return;
        }
    }
}
