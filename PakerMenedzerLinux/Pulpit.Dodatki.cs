using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Karteczki, zegar i kalendarz na tapecie.</summary>
internal sealed partial class Pulpit
{
    private readonly PulpitExtras extras; private readonly Dictionary<PulpitExtra, Border> plates = new(); private readonly HashSet<(int, int)> covered = new(); private Action<DateTime>? ticks; private DateTime month = DateTime.Today; private bool unsaved;

    private static readonly (string Id, string Back, string Head, string Pl, string En)[] NoteColors =
    {
        ("zolty", "#fef08a", "#facc15", "Żółty", "Yellow"), ("zielony", "#bbf7d0", "#4ade80", "Zielony", "Green"), ("niebieski", "#bfdbfe", "#60a5fa", "Niebieski", "Blue"), ("rozowy", "#fbcfe8", "#f472b6", "Różowy", "Pink"), ("szary", "#e2e8f0", "#94a3b8", "Szary", "Grey"),
    };

    private static (string Id, string Back, string Head, string Pl, string En) NoteColor(string id) => NoteColors.FirstOrDefault(c => c.Id == id) is { Id: not null } c ? c : NoteColors[0];
    private void Toggle(string kind) { if (extras.List.FirstOrDefault(e => e.Kind == kind) is { } e) Remove(e); else AddExtra(kind, null); }

    private void AddExtra(string kind, Point? click)
    {
        var e = new PulpitExtra { Kind = kind }; double w = deskScroll.Bounds.Width, h = deskScroll.Bounds.Height;
        // pierwsze wolne miejsce od prawej, żeby nowa rzecz nie zakryła poprzedniej
        var taken = extras.List.Select(x => x.At(cols, rows, (int)w, (int)h)).OfType<(int X, int Y, int W, int H)>().Select(p => new Rect(p.X, p.Y, p.W, p.H)).ToList(); var (ew, eh) = e.Default; Point? at = click is { } c && c.X + ew <= w && c.Y + eh <= h ? c : null;
        for (int x = (int)w - ew - 16; x >= 0 && at == null; x -= 40) for (int y = 16; y + eh <= h; y += 20) if (!taken.Any(t => t.Inflate(8).Intersects(new Rect(x, y, ew, eh)))) { at = new Point(x, y); break; }
        if (at is not { } p) { Toast(L.Pick("Na tak małym oknie to się nie zmieści. Powiększ okno albo włącz pełny ekran (F11).", "This doesn’t fit in such a small window. Enlarge the window or use full screen (F11).")); return; }
        e.Put(cols, rows, (int)p.X, (int)p.Y, ew, eh, (int)w, (int)h); extras.List.Add(e); unsaved = true; SaveExtras(); BuildExtras(); Arrange();
        if (kind == PulpitExtra.Note && plates[e].Tag is TextBox box) box.Focus();
    }

    private void SaveExtras() { if (!unsaved) return; unsaved = false; try { extras.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); } }

    private void BuildExtras()
    {
        foreach (var p in plates.Values) desk.Children.Remove(p); plates.Clear(); ticks = null;
        foreach (var e in extras.List) { var b = e.Kind == PulpitExtra.Note ? NotePlate(e) : e.Kind == PulpitExtra.Clock ? ClockPlate(e) : CalendarPlate(e); b.ZIndex = 5; plates[e] = b; desk.Children.Add(b); }
        TickExtras(DateTime.Now); PlaceExtras(deskScroll.Bounds.Width, deskScroll.Bounds.Height);
    }

    private void PlaceExtras(double w, double h)
    {
        covered.Clear(); if (w < 1 || h < 1) return;
        foreach (var (e, b) in plates)
        {
            var at = e.At(cols, rows, (int)w, (int)h); b.IsVisible = at != null; if (at is not { } p) continue;
            Canvas.SetLeft(b, p.X); Canvas.SetTop(b, p.Y); b.Width = p.W; b.Height = p.H;
            for (int x = p.X / Kafel.W; x <= (p.X + p.W - 1) / Kafel.W; x++) for (int y = p.Y / Kafel.H; y <= (p.Y + p.H - 1) / Kafel.H; y++) covered.Add((x, y));
        }
    }

    private void TickExtras(DateTime now) { ticks?.Invoke(now); if (now.Second % 5 == 0) SaveExtras(); }

    /// <summary>Przesuwanie myszą za handle; z grip = zmiana rozmiaru.</summary>
    private void Movable(PulpitExtra e, Border plate, Control handle, bool grip = false)
    {
        Point? from = null; Rect start = default;
        handle.PointerPressed += (_, a) => { if (!a.GetCurrentPoint(handle).Properties.IsLeftButtonPressed) return; a.Handled = true; if (set.Locked) { LockedNote(); return; } from = a.GetPosition(desk); start = new Rect(Canvas.GetLeft(plate), Canvas.GetTop(plate), plate.Width, plate.Height); a.Pointer.Capture(handle); };
        handle.PointerMoved += (_, a) =>
        {
            if (from is not { } f) return; var d = a.GetPosition(desk) - f; double w = deskScroll.Bounds.Width, h = deskScroll.Bounds.Height;
            if (grip) { plate.Width = Math.Clamp(start.Width + d.X, e.Least.W, Math.Max(e.Least.W, w - start.X)); plate.Height = Math.Clamp(start.Height + d.Y, e.Least.H, Math.Max(e.Least.H, h - start.Y)); }
            else { Canvas.SetLeft(plate, Math.Clamp(start.X + d.X, 0, Math.Max(0, w - start.Width))); Canvas.SetTop(plate, Math.Clamp(start.Y + d.Y, 0, Math.Max(0, h - start.Height))); }
        };
        handle.PointerReleased += (_, a) =>
        {
            if (from == null) return; from = null; a.Pointer.Capture(null);
            e.Put(cols, rows, (int)Canvas.GetLeft(plate), (int)Canvas.GetTop(plate), (int)plate.Width, (int)plate.Height, (int)deskScroll.Bounds.Width, (int)deskScroll.Bounds.Height); unsaved = true; SaveExtras(); Arrange();
        };
    }

    private void Remove(PulpitExtra e) { extras.List.Remove(e); unsaved = true; SaveExtras(); BuildExtras(); Arrange(); }
    private Border Plain(PulpitExtra e, Control child, string name, Func<MenuItem>? more = null)
    {
        var b = new Border { Background = Rys.Plate, BorderBrush = Rys.Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Child = child }; Avalonia.Automation.AutomationProperties.SetName(b, name); Movable(e, b, b);
        b.ContextRequested += (_, a) => { a.Handled = true; Menu(more?.Invoke(), new Separator(), Item(L.Pick("Usuń z Pulpitu", "Remove from the desktop"), () => Remove(e))).ShowAt(b, true); }; return b;
    }

    private Border NotePlate(PulpitExtra e)
    {
        var c = NoteColor(e.Color);
        async void Delete() { if (e.Text.Trim().Length == 0 || await Ask(L.Pick("Usunąć tę karteczkę? Tego nie da się cofnąć.", "Delete this note? This can’t be undone."), L.Pick("Usuń karteczkę", "Delete note"))) Remove(e); }
        var close = new Button { Content = "✕", Foreground = Brushes.Black, Background = Brushes.Transparent, Padding = new Thickness(8, 3), HorizontalAlignment = HorizontalAlignment.Right, FontSize = 12 }; close.Click += (_, _) => Delete();
        var head = new Panel { Background = Rys.B(c.Head), Height = 26, Children = { close } };
        var box = new TextBox { Text = e.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0), Foreground = Brushes.Black, Background = Rys.B(c.Back), CaretBrush = Brushes.Black, CornerRadius = new CornerRadius(0), FontSize = 14, Padding = new Thickness(12, 8) };
        // kartka jest jasna w obu motywach, także pod myszą i podczas pisania
        foreach (var k in new[] { "PointerOver", "Focused" }) { box.Resources["TextControlBackground" + k] = Rys.B(c.Back); box.Resources["TextControlForeground" + k] = Brushes.Black; box.Resources["TextControlBorderBrush" + k] = Brushes.Transparent; box.Resources["TextControlBorderThemeThickness" + k] = new Thickness(0); }
        box.TextChanged += (_, _) => { if (e.Text == (box.Text ?? "")) return; e.Text = box.Text ?? ""; unsaved = true; }; box.LostFocus += (_, _) => SaveExtras();
        var grip = new Border { Width = 16, Height = 16, Background = Rys.B(c.Head), CornerRadius = new CornerRadius(8, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Cursor = new Cursor(StandardCursorType.BottomRightCorner) }; SetRow(box, 1); SetRow(grip, 1);
        var plate = new Border { ClipToBounds = true, CornerRadius = new CornerRadius(4), Child = new Grid { RowDefinitions = new("Auto,*"), Children = { head, box, grip } }, Tag = box }; Movable(e, plate, head); Movable(e, plate, grip, true);
        head.ContextRequested += (_, a) => { a.Handled = true; Menu(Item(L.Pick("Nowa karteczka", "New note"), () => AddExtra(PulpitExtra.Note, new Point(Canvas.GetLeft(plate) + 28, Canvas.GetTop(plate) + 28))), Sub(L.Pick("Kolor", "Colour"), NoteColors.Select(n => (Control?)Item(L.Pick(n.Pl, n.En), () => { e.Color = n.Id; unsaved = true; SaveExtras(); BuildExtras(); }, n.Id == c.Id)).ToArray()), Item(L.Pick("Usuń karteczkę", "Delete note"), Delete)).ShowAt(head, true); };
        return plate;
    }

    private Border ClockPlate(PulpitExtra e)
    {
        MenuItem Face() => Item(L.Pick("Tarcza ze wskazówkami", "Clock face with hands"), () =>
        {
            // prawa krawędź zostaje na miejscu, bo zegar zwykle stoi po prawej
            var b = plates[e]; double w = deskScroll.Bounds.Width, h = deskScroll.Bounds.Height, right = Canvas.GetLeft(b) + b.Width; e.Hands = !e.Hands; var (nw, nh) = e.Default;
            e.Put(cols, rows, (int)Math.Max(0, right - nw), (int)Math.Clamp(Canvas.GetTop(b), 0, Math.Max(0, h - nh)), nw, nh, (int)w, (int)h); unsaved = true; SaveExtras(); BuildExtras(); Arrange();
        }, e.Hands);
        if (e.Hands)
        {
            var dial = new Tarcza(); var under = new TextBlock { FontSize = 13, Foreground = Rys.Fore, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; SetRow(under, 1);
            ticks += now => { dial.Set(now); under.Text = L.Day(now) + ", " + L.Date(now); }; return Plain(e, new Grid { RowDefinitions = new("152,*"), Children = { dial, under } }, L.Pick("Zegar", "Clock"), Face);
        }
        var big = new TextBlock { FontSize = 46, FontWeight = FontWeight.SemiBold, Foreground = Rys.Fore, HorizontalAlignment = HorizontalAlignment.Center }; var small = new TextBlock { FontSize = 14, Foreground = Rys.Fore, HorizontalAlignment = HorizontalAlignment.Center };
        ticks += now => { big.Text = now.ToString("HH:mm"); small.Text = L.Day(now) + ", " + L.Date(now); }; return Plain(e, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { big, small } }, L.Pick("Zegar", "Clock"), Face);
    }

    private Border CalendarPlate(PulpitExtra e)
    {
        var name = new TextBlock { FontWeight = FontWeight.SemiBold, Foreground = Rys.Fore, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = 15 }; var days = new UniformGrid { Columns = 7 }; DateTime drawn = default;
        void Fill()
        {
            days.Children.Clear(); drawn = DateTime.Today; name.Text = L.Month(month); var first = new DateTime(month.Year, month.Month, 1); var day = first.AddDays(-(((int)first.DayOfWeek + 6) % 7)); int n = 0;
            foreach (var m in L.Marks) days.Children.Add(new TextBlock { Text = m, FontSize = 11, Foreground = n++ == 6 ? Rys.Sunday : Rys.Fore, Opacity = .8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            for (int i = 0; i < 42; i++, day = day.AddDays(1))
            {
                bool today = day == DateTime.Today; var t = new TextBlock { Text = day.Day.ToString(), FontSize = 13, FontWeight = today ? FontWeight.Bold : FontWeight.Normal, Foreground = today ? Rys.OnAccent : day.DayOfWeek == DayOfWeek.Sunday ? Rys.Sunday : Rys.Fore, Opacity = day.Month == month.Month || today ? 1 : .45, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                days.Children.Add(new Border { Width = 27, Height = 27, CornerRadius = new CornerRadius(14), Background = today ? Rys.Accent : Brushes.Transparent, Child = t });
            }
        }
        Button Go(string text, int step) { var b = new Button { Content = text, Foreground = Rys.Fore, Background = Brushes.Transparent, Padding = new Thickness(10, 2), FontSize = 16 }; b.Click += (_, _) => { month = month.AddMonths(step); Fill(); }; return b; }
        var back = Go("‹", -1); var next = Go("›", 1); SetColumn(name, 1); SetColumn(next, 2); SetRow(days, 1); Fill(); ticks += _ => { if (drawn != DateTime.Today) { month = DateTime.Today; Fill(); } };
        return Plain(e, new Grid { RowDefinitions = new("Auto,*"), Margin = new Thickness(8), Children = { new Grid { ColumnDefinitions = new("Auto,*,Auto"), Children = { back, name, next } }, days } }, L.Pick("Kalendarz", "Calendar"), () => Item(L.Pick("Dzisiaj", "Today"), () => { month = DateTime.Today; Fill(); }));
    }

    /// <summary>Okrągła tarcza zegara.</summary>
    private sealed class Tarcza : Control
    {
        private DateTime now; public void Set(DateTime t) { if (t.Minute == now.Minute && t.Hour == now.Hour) return; now = t; InvalidateVisual(); }
        public override void Render(DrawingContext g)
        {
            var c = new Point(Bounds.Width / 2, Bounds.Height / 2 + 4); double r = 66; Point At(double turn, double len) => new(c.X + Math.Sin(turn * 2 * Math.PI) * len, c.Y - Math.Cos(turn * 2 * Math.PI) * len);
            for (int i = 0; i < 60; i++) using (g.PushOpacity(i % 5 == 0 ? 1 : .45)) g.DrawLine(new Pen(Rys.Fore, i % 5 == 0 ? 2 : 1), At(i / 60.0, i % 5 == 0 ? r - 9 : r - 3), At(i / 60.0, r));
            g.DrawLine(new Pen(Rys.Fore, 5, null, PenLineCap.Round), c, At((now.Hour % 12 + now.Minute / 60.0) / 12, r * .52)); g.DrawLine(new Pen(Rys.Accent, 3, null, PenLineCap.Round), c, At(now.Minute / 60.0, r * .8)); g.DrawEllipse(Rys.Accent, null, c, 5, 5);
        }
    }
}
