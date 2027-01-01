using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Małe okno z polami w kolorach Menedżera: hasła Sejfu, klucz awaryjny, PIN i Zdjęcia Google.</summary>
internal sealed class Okienko : Window
{
    private readonly StackPanel body = new() { Spacing = 8, Width = 450 }, buttons = new() { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
    private readonly TextBlock error = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false, Foreground = Rys.B(Rys.Dark ? "#fdba74" : "#9a3412"), FontWeight = FontWeight.SemiBold };
    private readonly List<TextBox> fields = new(); private bool busy, done;
    /// <summary>Gdy zwraca tekst, okna nie da się jeszcze zamknąć i ten tekst mówi dlaczego.</summary>
    public Func<string?>? Hold;

    public Okienko(string title)
    {
        Title = title; SizeToContent = SizeToContent.WidthAndHeight; CanResize = false; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Rys.Card; Foreground = Rys.Ink; ShowInTaskbar = false;
        Content = new Border { Padding = new Thickness(22), Child = body };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); }; Front(this, () => fields.FirstOrDefault() ?? body.Children.OfType<CheckBox>().FirstOrDefault() as Control);
        Closing += (_, e) => { if (done || e.CloseReason != WindowCloseReason.WindowClosing) return; if (busy) e.Cancel = true; else if (Hold?.Invoke() is { } why) { e.Cancel = true; Fail(why); } };
    }

    /// <summary>Okno otwarte zaraz po zamknięciu poprzedniego bywa bez klawiatury, bo menedżer okien jeszcze przełącza.</summary>
    public static void Front(Window w, Func<Control?> first) => w.Opened += async (_, _) => { w.Activate(); first()?.Focus(); await Task.Delay(120); if (!w.IsActive) w.Activate(); first()?.Focus(); };

    public TextBlock Note(string text, bool warning = false) { var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = warning ? error.Foreground : Rys.Ink }; body.Children.Add(t); return t; }
    public T Put<T>(T control) where T : Control { body.Children.Add(control); return control; }

    public TextBox Field(string label, bool secret, int max = 200)
    {
        var box = new TextBox { MaxLength = max, PasswordChar = secret ? '•' : default }; Avalonia.Automation.AutomationProperties.SetName(box, label); box.TextChanged += (_, _) => error.IsVisible = false;
        body.Children.Add(new StackPanel { Spacing = 3, Children = { new TextBlock { Text = label, Foreground = Rys.Muted }, box } }); fields.Add(box); return box;
    }

    public CheckBox Check(string text) { var c = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } }; c.IsCheckedChanged += (_, _) => error.IsVisible = false; body.Children.Add(c); return c; }
    /// <summary>Pokazuje wpisane znaki we wszystkich polach.</summary>
    public void ShowSwitch(string text) { var c = Check(text); c.IsCheckedChanged += (_, _) => { foreach (var f in fields) if (f.PasswordChar != default) f.RevealPassword = c.IsChecked == true; }; }
    public Button Link(string text, Action click) { var b = new Button { Content = text, Background = Brushes.Transparent, Foreground = error.Foreground, Padding = new Thickness(0, 4) }; b.Click += (_, _) => click(); body.Children.Add(b); return b; }
    public Button Button(string text, bool primary, Action click) { var b = new Button { Content = text, IsDefault = primary }; if (primary) { b.Background = Rys.Accent; b.Foreground = Rys.OnAccent; } b.Click += (_, _) => click(); buttons.Children.Add(b); return b; }
    public Button AddCancel() => Button(L.Pick("Anuluj", "Cancel"), false, Close);
    public void Fail(string text) { error.Text = text; error.IsVisible = true; }

    /// <summary>Kończy układanie i pokazuje okno; true = zakończone przez Done.</summary>
    public async Task<bool> Open(Window owner) { body.Children.Add(error); body.Children.Add(buttons); Icon = owner.Icon; await ShowDialog(owner); return done; }
    public void Done() { done = true; Close(); }

    /// <summary>Liczenie hasła trwa około sekundy, więc idzie w tle. false = wystąpił błąd (już pokazany).</summary>
    public async Task<bool> Work(Action work)
    {
        if (busy) return false;
        busy = true; body.IsEnabled = false; Cursor = new Cursor(StandardCursorType.Wait);
        try { await Task.Run(work); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(Pulpit.Explain(e)); return false; }
        finally { busy = false; Cursor = Cursor.Default; body.IsEnabled = true; }
    }
}

/// <summary>Okno folderu, kosza albo Sejfu wewnątrz Pulpitu: przesuwanie, zmiana rozmiaru, minimalizacja i powiększenie.</summary>
internal sealed class Okno : Border
{
    public enum Rodzaj { Folder, Trash, Vault }
    private static int counter;
    public int Number { get; } = ++counter;
    public Rodzaj Kind { get; }
    public string Dir { get; set; }
    /// <summary>W Sejfie: pokazywany folder; „” = wierzch.</summary>
    public string Node { get; set; } = "";
    public List<Kafel> Tiles { get; } = new();
    public WrapPanel List { get; } = new() { Margin = new Thickness(8) };
    public Panel Area { get; }
    public TextBlock Empty { get; } = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
    public TextBlock Title { get; } = new() { FontSize = 15, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    public Button Back { get; } = Small("←"); public Button Extra { get; } = Small("");
    public event Action? Closed, Minimized, Activated;
    private Rect? normal;

    private static Button Small(string text) => new() { Content = text, Background = Brushes.Transparent, CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 4), VerticalAlignment = VerticalAlignment.Center };

    public Okno(Rodzaj kind, string dir)
    {
        Kind = kind; Dir = dir; CornerRadius = new CornerRadius(12); BorderThickness = new Thickness(1); BoxShadow = BoxShadows.Parse("0 12 36 0 #50000000"); ClipToBounds = true;
        var min = Small("—"); var max = Small("▢"); var close = Small("✕"); min.Click += (_, _) => Minimized?.Invoke(); max.Click += (_, _) => Toggle(); close.Click += (_, _) => Closed?.Invoke();
        foreach (var (b, name) in new[] { (Back, L.Pick("Wstecz", "Back")), (close, L.Pick("Zamknij", "Close")) }) { ToolTip.SetTip(b, name); Avalonia.Automation.AutomationProperties.SetName(b, name); }
        var tail = new StackPanel { Orientation = Orientation.Horizontal, Children = { Extra, min, max, close } }; Grid.SetColumn(Title, 1); Grid.SetColumn(tail, 2);
        var head = new Grid { ColumnDefinitions = new("Auto,*,Auto"), ColumnSpacing = 6, Background = Brushes.Transparent, Children = { Back, Title, tail }, Margin = new Thickness(6, 4) };
        Area = new Panel { Background = Brushes.Transparent, Children = { new ScrollViewer { Content = List }, Empty } }; Grid.SetRow(Area, 1);
        var grip = new Border { Width = 18, Height = 18, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.BottomRightCorner), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Child = new TextBlock { Text = "◢", FontSize = 11, Opacity = .45 } }; Grid.SetRow(grip, 1);
        Child = new Grid { RowDefinitions = new("Auto,*"), Children = { head, Area, grip } };
        AddHandler(PointerPressedEvent, (_, _) => Activated?.Invoke(), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Point? from = null; Rect start = default;
        void Wire(Control c, bool size)
        {
            c.PointerPressed += (_, e) => { if (normal != null || !e.GetCurrentPoint(c).Properties.IsLeftButtonPressed) return; e.Handled = true; from = e.GetPosition((Visual)Parent!); start = new Rect(Canvas.GetLeft(this), Canvas.GetTop(this), Width, Height); e.Pointer.Capture(c); };
            c.PointerMoved += (_, e) =>
            {
                if (from is not { } f) return; var d = e.GetPosition((Visual)Parent!) - f; var room = ((Control)Parent!).Bounds.Size;
                if (size) { Width = Math.Clamp(start.Width + d.X, 300, Math.Max(300, room.Width - start.X)); Height = Math.Clamp(start.Height + d.Y, 190, Math.Max(190, room.Height - start.Y)); }
                else { Canvas.SetLeft(this, Math.Clamp(start.X + d.X, 90 - Width, Math.Max(0, room.Width - 90))); Canvas.SetTop(this, Math.Clamp(start.Y + d.Y, 0, Math.Max(0, room.Height - 40))); }
            };
            c.PointerReleased += (_, e) => { from = null; e.Pointer.Capture(null); };
        }
        Wire(head, false); Wire(grip, true); head.DoubleTapped += (_, e) => { if (e.Source is not Button) Toggle(); };
    }

    public void Place(Rect r) { Canvas.SetLeft(this, r.X); Canvas.SetTop(this, r.Y); Width = r.Width; Height = r.Height; }

    private void Toggle()
    {
        if (normal is { } back) { normal = null; Place(back); Fit(); } else { normal = new Rect(Canvas.GetLeft(this), Canvas.GetTop(this), Width, Height); Fit(); }
    }

    /// <summary>Po zmianie rozmiaru Pulpitu okno zostaje w całości widoczne.</summary>
    public void Fit()
    {
        if (Parent is not Control { Bounds: { Width: > 50, Height: > 50 } room }) return;
        if (normal != null) { Place(new Rect(0, 0, room.Width, room.Height)); return; }
        double w = Math.Min(Width, room.Width), h = Math.Min(Height, room.Height); Place(new Rect(Math.Clamp(Canvas.GetLeft(this), 0, room.Width - w), Math.Clamp(Canvas.GetTop(this), 0, room.Height - h), w, h));
    }

    public void Style(bool active) { Background = Rys.Card; BorderBrush = active ? Rys.Accent : Rys.Line; Title.Foreground = active ? Rys.Ink : Rys.Muted; Empty.Foreground = Rys.Muted; }
}

/// <summary>Bezczynność i blokada ekranu. Na nieznanym środowisku zwraca null i wtedy liczy się tylko praca w Pulpicie.</summary>
internal static class Czuwanie
{
    [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern IntPtr XOpenDisplay(IntPtr name);
    [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern IntPtr XDefaultRootWindow(IntPtr display);
    [System.Runtime.InteropServices.DllImport("libXss.so.1")] private static extern IntPtr XScreenSaverAllocInfo();
    [System.Runtime.InteropServices.DllImport("libXss.so.1")] private static extern int XScreenSaverQueryInfo(IntPtr display, IntPtr drawable, IntPtr info);
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] private struct Info { public IntPtr Window; public int State, Kind; public UIntPtr Til, Idle, Mask; }
    private static IntPtr display, info; private static bool failed = Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland"; // Wayland nie mówi programom X11 o klawiaturze w innych oknach

    public static TimeSpan? Idle()
    {
        if (failed) return null;
        try
        {
            if (display == 0) { display = XOpenDisplay(0); info = display == 0 ? 0 : XScreenSaverAllocInfo(); }
            if (display == 0 || info == 0 || XScreenSaverQueryInfo(display, XDefaultRootWindow(display), info) == 0) { failed = true; return null; }
            return TimeSpan.FromMilliseconds((ulong)System.Runtime.InteropServices.Marshal.PtrToStructure<Info>(info).Idle);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { failed = true; return null; }
    }

    [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern IntPtr XInternAtom(IntPtr display, string name, bool existing);
    [System.Runtime.InteropServices.DllImport("libX11.so.6")] private static extern int XSync(IntPtr display, bool discard);
    /// <summary>Nazwy schowka i formatów: Avalonia tylko ich szuka, więc zanim wystartuje, muszą już istnieć.</summary>
    public static void Formats(params string[] names)
    {
        try { var d = XOpenDisplay(0); if (d == 0) return; foreach (var n in names) XInternAtom(d, n, false); XSync(d, false); } // połączenie zostaje: po zamknięciu ostatniego serwer mógłby się zresetować
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
    }

    private static bool mute;
    /// <summary>Czy ekran jest zablokowany (systemd-logind; GNOME, KDE i inne ustawiają LockedHint).</summary>
    public static async Task<bool> Locked()
    {
        if (mute || Environment.GetEnvironmentVariable("XDG_SESSION_ID") is not { Length: > 0 } id) return false;
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("loginctl") { ArgumentList = { "show-session", id, "-p", "LockedHint", "--value" }, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
            var text = await p.StandardOutput.ReadToEndAsync(); await p.WaitForExitAsync(); return text.Trim() == "yes";
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { mute = true; return false; }
    }
}
