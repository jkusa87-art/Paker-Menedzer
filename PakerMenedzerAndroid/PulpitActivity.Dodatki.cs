using System.Globalization;
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Views;
using Android.Widget;
using Paker.Desktop;

namespace PakerMenedzer.Droid;

/// <summary>Karteczki, zegar, kalendarz i ramki. Na wąskim ekranie nie leżą dowolnie jak na Windows, tylko układają się same: dodatki, ramki, reszta ikon.</summary>
public sealed partial class PulpitActivity
{
    private ScrollView board = null!; private LinearLayout boardBox = null!; private readonly List<Action> ticks = new(); private DateTime month = First(DateTime.Today);
    private static DateTime First(DateTime d) => new(d.Year, d.Month, 1);

    /// <summary>Te same kolory co na Windows: tło karteczki, belka, nazwa.</summary>
    private static (string Id, string Back, string Head, string Title)[] Colors => new[]
    {
        ("zolty", "#FEF08A", "#FACC15", L.Pick("Żółty", "Yellow")), ("zielony", "#BBF7D0", "#4ADE80", L.Pick("Zielony", "Green")), ("niebieski", "#BFDBFE", "#60A5FA", L.Pick("Niebieski", "Blue")),
        ("rozowy", "#FBCFE8", "#F472B6", L.Pick("Różowy", "Pink")), ("szary", "#E2E8F0", "#94A3B8", L.Pick("Szary", "Grey")),
    };
    private static (string Id, string Back, string Head, string Title) ColorOf(string id) { var all = Colors; return all[Math.Max(0, Array.FindIndex(all, c => c.Id == id))]; }
    private static readonly Color Dark = Color.ParseColor("#1C1917");

    private bool AtRoot => !trash && V == null && dir.Equals(Store.Root, StringComparison.OrdinalIgnoreCase);
    private bool HasBoard => AtRoot && (link.Extras.List.Count > 0 || link.Layout.Frames.Count > 0);

    private void SaveExtras() { try { link.Extras.Save(); link.SaveLayout(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); } Reload(); }

    private void ShowBoard()
    {
        bool on = HasBoard; view.Visibility = on ? ViewStates.Gone : ViewStates.Visible; board.Visibility = on ? ViewStates.Visible : ViewStates.Gone;
        if (!on) { ticks.Clear(); boardBox.RemoveAllViews(); return; }
        empty.Text = "";
        PakerPilot.Keep(boardBox, () =>
        {
            ticks.Clear(); boardBox.RemoveAllViews(); LinearLayout.LayoutParams Wide() => new(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
            if (link.Extras.List.Count > 0)
            {
                var row = new Flow(this, 0, D(10));
                foreach (var e in link.Extras.List.OrderBy(e => e.Kind switch { PulpitExtra.Clock => 0, PulpitExtra.Calendar => 1, _ => 2 })) row.AddView(e.Kind switch { PulpitExtra.Clock => ClockView(e), PulpitExtra.Calendar => CalendarView(e), _ => NoteView(e) });
                boardBox.AddView(row, Wide());
            }
            var left = Enumerable.Range(0, cells.Count).ToList();
            if (link.Layout.Frames.Count > 0)
            {
                var frames = new Flow(this, D(340), D(10));
                foreach (var f in link.Layout.Frames)
                {
                    var names = f.Items.ToHashSet(StringComparer.OrdinalIgnoreCase); var mine = left.Where(i => names.Contains(cells[i].Name)).ToList(); left.RemoveAll(mine.Contains); frames.AddView(FrameView(f, mine));
                }
                boardBox.AddView(frames, Wide());
            }
            boardBox.AddView(Icons(left), Wide());
        });
    }

    private Flow Icons(IEnumerable<int> which)
    {
        var flow = new Flow(this, D(92), 0);
        foreach (var i in which)
        {
            var c = cells[i]; var v = CellView(i, null, null); v.Clickable = true; v.Focusable = true; v.Background = new RippleDrawable(Android.Content.Res.ColorStateList.ValueOf(Color.Argb(70, 255, 255, 255)), null, Ui.Round(this, Color.White, 10));
            v.Click += (_, _) => Open(c); v.LongClick += (_, e) => { e.Handled = true; CellMenu(c); }; flow.AddView(v);
        }
        return flow;
    }

    /// <summary>Dotknięcie, przytrzymanie i przycisk MENU na pilocie.</summary>
    private static T Act<T>(T v, Action click, Action hold) where T : View { v.Clickable = true; v.Focusable = true; v.Click += (_, _) => click(); v.LongClick += (_, e) => { e.Handled = true; hold(); }; return v; }
    private Drawable Plate() => Ui.Round(this, Color.Argb(175, 15, 23, 42), 12, Color.Argb(70, 255, 255, 255));

    // ───────── ramki ─────────
    private View FrameView(PulpitLayout.Frame f, List<int> icons)
    {
        var color = Color.ParseColor(ColorOf(f.Color).Head); var box = new LinearLayout(this) { Orientation = Orientation.Vertical, Background = Ui.Round(this, Color.Argb(150, 15, 23, 42), 12, color) }; box.SetPadding(D(2), D(2), D(2), D(4));
        var head = Ui.Label(this, f.Title, 14, Dark, true); head.Gravity = GravityFlags.Center; head.SetSingleLine(true); head.Ellipsize = TextUtils.TruncateAt.End; head.SetPadding(D(10), D(7), D(10), D(7)); head.Background = Ui.Round(this, color, 10);
        box.AddView(Act(head, () => FrameMenu(f), () => FrameMenu(f)), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        if (icons.Count > 0) box.AddView(Icons(icons), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        else { var hint = Ui.Label(this, L.Pick("Pusta ramka. Dotknij tytułu, żeby wybrać ikony.", "Empty frame. Tap the title to choose icons."), 13, Color.White); hint.Gravity = GravityFlags.Center; hint.SetPadding(D(12), D(14), D(12), D(14)); box.AddView(hint); }
        return box;
    }

    private void NewFrame()
    {
        var title = L.Pick("Ramka", "Frame"); AskName(title, title, name => { var f = new PulpitLayout.Frame { Title = name, Color = "niebieski" }; link.Layout.Frames.Add(f); SaveExtras(); PickIcons(f); });
    }

    private void FrameMenu(PulpitLayout.Frame f)
    {
        int at = link.Layout.Frames.IndexOf(f);
        Menu(f.Title, (L.Pick("Wybierz ikony…", "Choose icons…"), () => PickIcons(f)), (L.Pick("Zmień nazwę", "Rename"), () => AskName(L.Pick("Zmień nazwę", "Rename"), f.Title, n => { f.Title = n; SaveExtras(); })),
            (L.Pick("Kolor", "Colour"), () => PickColor(f.Color, c => { f.Color = c; SaveExtras(); })),
            at > 0 ? (L.Pick("Przesuń wyżej", "Move up"), () => { link.Layout.Frames.RemoveAt(at); link.Layout.Frames.Insert(at - 1, f); SaveExtras(); }) : null,
            (L.Pick("Usuń ramkę (ikony zostaną)", "Remove the frame (icons stay)"), () => { link.Layout.Frames.Remove(f); SaveExtras(); }));
    }

    private void PickIcons(PulpitLayout.Frame f)
    {
        if (!AtRoot) return;
        var all = cells.ToList(); if (all.Count == 0) return;
        var chosen = all.Select(c => f.Items.Contains(c.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
        Show(Dialog().SetTitle(f.Title)!.SetMultiChoiceItems(all.Select(Shown).ToArray(), chosen, (_, e) => chosen[e.Which] = e.IsChecked)!.SetNegativeButton(L.S("cancel"), (_, _) => { })!.SetPositiveButton(L.S("ok"), (_, _) =>
        {
            for (int i = 0; i < all.Count; i++) Put(all[i].Name, chosen[i] ? f : null, f);
            SaveExtras();
        })!);
    }

    /// <summary>Ikona należy najwyżej do jednej ramki. from = wyjmij tylko z tej.</summary>
    private void Put(string name, PulpitLayout.Frame? into, PulpitLayout.Frame? from = null)
    {
        if (into != null && into.Items.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
        foreach (var f in link.Layout.Frames) if (into != null || from == null || f == from) f.Items.RemoveAll(i => i.Equals(name, StringComparison.OrdinalIgnoreCase));
        into?.Items.Add(name);
    }

    private void IntoFrame(Cell c)
    {
        var now = link.Layout.Frames.FirstOrDefault(f => f.Items.Contains(c.Name, StringComparer.OrdinalIgnoreCase));
        Menu(L.Pick("Do ramki…", "To a frame…"), link.Layout.Frames.Where(f => f != now).Select(f => ((string, Action)?)(f.Title, () => { Put(c.Name, f); SaveExtras(); })).Append(now == null ? null : (L.Pick("Wyjmij z ramki", "Take out of the frame"), () => { Put(c.Name, null); SaveExtras(); })).ToArray());
    }

    private void PickColor(string now, Action<string> done) => Menu(L.Pick("Kolor", "Colour"), Colors.Select(c => ((string, Action)?)((c.Id == ColorOf(now).Id ? "☑ " : "☐ ") + c.Title, () => done(c.Id))).ToArray());

    // ───────── karteczki ─────────
    private void ExtrasMenu()
    {
        void Toggle(string kind) { if (link.Extras.List.RemoveAll(e => e.Kind == kind) == 0) link.Extras.List.Add(new PulpitExtra { Kind = kind }); SaveExtras(); }
        string Mark(string kind) => link.Extras.List.Any(e => e.Kind == kind) ? "☑ " : "☐ ";
        Menu(L.Pick("Dodaj na Pulpit", "Add to the desktop"), (L.Pick("Karteczka", "Sticky note"), () => EditNote(null)), (L.Pick("Ramka na ikony", "Icon frame"), NewFrame),
            (Mark(PulpitExtra.Clock) + L.Pick("Zegar", "Clock"), () => Toggle(PulpitExtra.Clock)), (Mark(PulpitExtra.Calendar) + L.Pick("Kalendarz", "Calendar"), () => Toggle(PulpitExtra.Calendar)));
    }

    private View NoteView(PulpitExtra e)
    {
        var c = ColorOf(e.Color); var box = new LinearLayout(this) { Orientation = Orientation.Vertical, Background = Ui.Round(this, Color.ParseColor(c.Back), 6), ContentDescription = L.Pick("Karteczka", "Sticky note") + ": " + e.Text };
        var strip = new View(this) { Background = Ui.Round(this, Color.ParseColor(c.Head), 6) }; box.AddView(strip, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, D(14)));
        var text = Ui.Label(this, e.Text, 14, Dark); text.SetMinLines(4); text.SetMaxLines(9); text.Ellipsize = TextUtils.TruncateAt.End; text.SetPadding(D(10), D(6), D(10), D(10)); box.AddView(text);
        box.LayoutParameters = new ViewGroup.LayoutParams(D(170), ViewGroup.LayoutParams.WrapContent);
        return Act(box, () => EditNote(e), () => Menu(L.Pick("Karteczka", "Sticky note"), (L.Pick("Otwórz", "Open"), () => EditNote(e)), (L.Pick("Kolor", "Colour"), () => PickColor(e.Color, id => { e.Color = id; SaveExtras(); })),
            (L.Pick("Usuń karteczkę", "Delete note"), () => { void Gone() { link.Extras.List.Remove(e); SaveExtras(); } if (e.Text.Trim().Length == 0) Gone(); else Confirm(L.Pick("Usunąć tę karteczkę? Tego nie da się cofnąć.", "Delete this note? This can’t be undone."), L.Pick("Usuń karteczkę", "Delete note"), Gone); })));
    }

    /// <summary>Tekst zapisuje się przy każdym zamknięciu okna, także przez gest wstecz.</summary>
    private void EditNote(PulpitExtra? e)
    {
        var c = ColorOf(e?.Color ?? ""); var edit = new EditText(this) { Text = e?.Text ?? "", Gravity = GravityFlags.Top | GravityFlags.Start }; edit.SetBackgroundColor(Color.ParseColor(c.Back)); edit.SetTextColor(Dark); edit.SetTextSize(Android.Util.ComplexUnitType.Sp, 17); edit.SetMinLines(7);
        edit.InputType = InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences; edit.SetPadding(D(18), D(14), D(18), D(14)); edit.SetFilters(new IInputFilter[] { new InputFilterLengthFilter(20_000) }); edit.SetSelection(edit.Text?.Length ?? 0);
        var d = Dialog().SetTitle(L.Pick("Karteczka", "Sticky note"))!.SetView(edit)!.SetPositiveButton(L.Pick("Gotowe", "Done"), (_, _) => { })!.Create()!; PakerKlawiatura.Attach(this, edit, d.Window);
        d.DismissEvent += (_, _) =>
        {
            var text = edit.Text ?? ""; if (IsDestroyed || (e?.Text ?? "") == text) return;
            if (e == null) link.Extras.List.Add(new PulpitExtra { Text = text }); else e.Text = text;
            SaveExtras();
        };
        d.Show(); PakerPilot.Attach(d.Window); Track(d); edit.RequestFocus(); d.Window?.SetSoftInputMode(SoftInput.StateVisible | SoftInput.AdjustResize);
    }

    // ───────── zegar i kalendarz ─────────
    private static CultureInfo Words { get { try { return new CultureInfo(L.Lang); } catch (CultureNotFoundException) { return CultureInfo.CurrentCulture; } } }
    private void Remove(PulpitExtra e) { link.Extras.List.Remove(e); SaveExtras(); }

    private View ClockView(PulpitExtra e)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical, Background = Plate(), ContentDescription = L.Pick("Zegar", "Clock") }; box.SetGravity(GravityFlags.Center); box.SetPadding(D(14), D(8), D(14), D(10));
        var date = Ui.Label(this, "", 14, Color.White); date.Gravity = GravityFlags.Center; TextView? big = null; Face? face = null;
        if (e.Hands) box.AddView(face = new Face(this), new LinearLayout.LayoutParams(D(140), D(140))); else { big = Ui.Label(this, "", 42, Color.White, true); big.Gravity = GravityFlags.Center; box.AddView(big); }
        box.AddView(date);
        void Tick()
        {
            var now = DateTime.Now; date.Text = now.ToString("dddd", Words) + ", " + now.ToString("M", Words); face?.Invalidate();
            if (big != null) big.Text = now.ToString(Android.Text.Format.DateFormat.Is24HourFormat(this) ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);
        }
        Tick(); ticks.Add(Tick); box.LayoutParameters = new ViewGroup.LayoutParams(D(e.Hands ? 190 : 240), ViewGroup.LayoutParams.WrapContent);
        void Options() => Menu(L.Pick("Zegar", "Clock"), ((e.Hands ? "☑ " : "☐ ") + L.Pick("Tarcza ze wskazówkami", "Clock face with hands"), () => { e.Hands = !e.Hands; SaveExtras(); }), (L.Pick("Usuń z Pulpitu", "Remove from the desktop"), () => Remove(e)));
        return Act(box, Options, Options);
    }

    private sealed class Face : View
    {
        public Face(Context c) : base(c) { }
        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas); float r = Math.Min(Width, Height) / 2f * 0.94f, cx = Width / 2f, cy = Height / 2f, u = r / 68; using var p = new Paint(PaintFlags.AntiAlias) { StrokeCap = Paint.Cap.Round };
            void Line(double turn, float from, float to, float width, Color color) { double t = turn * 2 * Math.PI; float x = (float)Math.Sin(t), y = -(float)Math.Cos(t); p.StrokeWidth = width * u; p.Color = color; canvas.DrawLine(cx + x * from, cy + y * from, cx + x * to, cy + y * to, p); }
            for (int i = 0; i < 60; i++) Line(i / 60.0, i % 5 == 0 ? r - 9 * u : r - 3 * u, r, i % 5 == 0 ? 2 : 1, Color.Argb(i % 5 == 0 ? 255 : 120, 255, 255, 255));
            var now = DateTime.Now; Line((now.Hour % 12 + now.Minute / 60.0) / 12, 0, r * 0.52f, 5, Color.White); Line(now.Minute / 60.0, 0, r * 0.8f, 3, Ui.Accent); p.Color = Ui.Accent; canvas.DrawCircle(cx, cy, 5 * u, p);
        }
    }

    private View CalendarView(PulpitExtra e)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical, Background = Plate(), ContentDescription = L.Pick("Kalendarz", "Calendar") }; box.SetPadding(D(8), D(6), D(8), D(8));
        var head = new LinearLayout(this); head.SetGravity(GravityFlags.CenterVertical); var name = Ui.Label(this, "", 15, Color.White, true); name.Gravity = GravityFlags.Center; name.SetSingleLine(true); name.SetPadding(0, D(8), 0, D(8)); var days = new Days(this, Words); var today = DateTime.Today;
        void Go(DateTime to) { month = First(to); name.Text = month.ToString("Y", Words); days.Month = month; days.Invalidate(); }
        View Arrow(string sign, int step, string what) { var b = Ui.Label(this, sign, 24, Color.White, true); b.Gravity = GravityFlags.Center; b.ContentDescription = what; b.Clickable = true; b.Focusable = true; b.Click += (_, _) => Go(month.AddMonths(step)); return b; }
        void Options() => Menu(L.Pick("Kalendarz", "Calendar"), (L.Pick("Dzisiaj", "Today"), () => Go(DateTime.Today)), (L.Pick("Usuń z Pulpitu", "Remove from the desktop"), () => Remove(e)));
        head.AddView(Arrow("‹", -1, L.Pick("Poprzedni miesiąc", "Previous month")), new LinearLayout.LayoutParams(D(44), D(40))); head.AddView(Act(name, Options, Options), new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)); head.AddView(Arrow("›", 1, L.Pick("Następny miesiąc", "Next month")), new LinearLayout.LayoutParams(D(44), D(40)));
        box.AddView(head, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)); box.AddView(days, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, D(196))); Go(month);
        // o północy kalendarz sam przechodzi na nowy dzień
        ticks.Add(() => { if (today == DateTime.Today) return; if (month == First(today)) Go(DateTime.Today); else days.Invalidate(); today = DateTime.Today; });
        box.LayoutParameters = new ViewGroup.LayoutParams(D(272), ViewGroup.LayoutParams.WrapContent); return box;
    }

    private sealed class Days : View
    {
        public DateTime Month; private readonly CultureInfo words; private readonly int start = (Java.Util.Calendar.GetInstance(Java.Util.Locale.Default!)?.FirstDayOfWeek ?? 2) - 1;
        public Days(Context c, CultureInfo words) : base(c) => this.words = words;
        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas); float w = Width / 7f, h = Height / 7f; using var p = new Paint(PaintFlags.AntiAlias) { TextAlign = Paint.Align.Center };
            void Text(string s, int col, int row, Color color, bool bold) { p.Color = color; p.TextSize = h * (row == 0 ? 0.46f : 0.54f); p.SetTypeface(bold ? Typeface.DefaultBold : Typeface.Default); canvas.DrawText(s, (col + 0.5f) * w, (row + 0.5f) * h - (p.Ascent() + p.Descent()) / 2, p); }
            for (int i = 0; i < 7; i++) Text(words.DateTimeFormat.ShortestDayNames[(start + i) % 7], i, 0, Color.ParseColor("#CBD5E1"), false);
            var first = Month.AddDays(-(((int)Month.DayOfWeek - start + 7) % 7));
            for (int i = 0; i < 42; i++)
            {
                var d = first.AddDays(i); bool today = d == DateTime.Today; int col = i % 7, row = 1 + i / 7;
                if (today) { p.Color = Ui.Accent; canvas.DrawCircle((col + 0.5f) * w, (row + 0.5f) * h, h * 0.48f, p); }
                Text(d.Day.ToString(), col, row, today ? Ui.OnAccent : d.Month != Month.Month ? Color.Argb(110, 255, 255, 255) : d.DayOfWeek == DayOfWeek.Sunday ? Color.ParseColor("#FDBA74") : Color.White, today);
            }
        }
    }

    /// <summary>Układa widoki rzędami. column &gt; 0: równe kolumny co najmniej tej szerokości; 0: każdy widok ma własną szerokość, a rząd jest wyśrodkowany.</summary>
    private sealed class Flow : ViewGroup
    {
        private readonly int column, gap; private readonly List<Rect> spots = new();
        public Flow(Context c, int column, int gap) : base(c) { this.column = column; this.gap = gap; }
        protected override void OnMeasure(int widthSpec, int heightSpec)
        {
            int width = MeasureSpec.GetSize(widthSpec), y = 0, free = MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified); spots.Clear();
            int cols = column > 0 ? Math.Max(1, (width + gap) / (column + gap)) : 0, cell = cols > 0 ? (width - gap * (cols - 1)) / cols : 0; var row = new List<View>();
            void End()
            {
                if (row.Count == 0) return;
                int high = row.Max(v => v.MeasuredHeight), x = cols > 0 ? 0 : Math.Max(0, (width - row.Sum(v => v.MeasuredWidth) - gap * (row.Count - 1)) / 2);
                foreach (var v in row) { spots.Add(new Rect(x, y, x + v.MeasuredWidth, y + v.MeasuredHeight)); x += v.MeasuredWidth + gap; }
                y += high + gap; row.Clear();
            }
            for (int i = 0; i < ChildCount; i++)
            {
                var v = GetChildAt(i)!;
                if (cols > 0) v.Measure(MeasureSpec.MakeMeasureSpec(cell, MeasureSpecMode.Exactly), free);
                else v.Measure(MeasureSpec.MakeMeasureSpec(Math.Min(width, v.LayoutParameters?.Width is > 0 and var want ? want : width), MeasureSpecMode.Exactly), free);
                if (cols > 0 ? row.Count == cols : row.Count > 0 && row.Sum(r => r.MeasuredWidth + gap) + v.MeasuredWidth > width) End();
                row.Add(v);
            }
            End(); SetMeasuredDimension(width, y);
        }
        protected override void OnLayout(bool changed, int l, int t, int r, int b) { for (int i = 0; i < ChildCount && i < spots.Count; i++) GetChildAt(i)!.Layout(spots[i].Left, spots[i].Top, spots[i].Right, spots[i].Bottom); }
    }
}
