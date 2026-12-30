using System.Runtime.InteropServices;

namespace PakerMenedzer;

/// <summary>Ciemny motyw tam, gdzie rysuje sam Windows: belka okna i paski przewijania. Na starszych Windows nic nie zmienia.</summary>
internal static class DarkWindow
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr window, string? app, string? ids);
    [DllImport("uxtheme.dll", EntryPoint = "#135")] private static extern int SetPreferredAppMode(int mode);

    private static bool Supported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362); // 1903

    /// <summary>Przed utworzeniem pierwszego okna.</summary>
    public static void Start(bool dark)
    {
        if (!dark || !Supported) return;
        try { SetPreferredAppMode(2); } catch { }
        var done = new System.Runtime.CompilerServices.ConditionalWeakTable<Form, object>();
        // okna dialogowe programu dostają to samo zaraz po otwarciu
        Application.Idle += (_, _) =>
        {
            foreach (Form form in Application.OpenForms.Cast<Form>().ToArray())
                if (!done.TryGetValue(form, out var _)) { done.Add(form, form); Title(form); Scroll(form); }
        };
    }

    public static void Title(Form form)
    {
        if (!Supported || !form.IsHandleCreated) return;
        int on = 1;
        try { if (DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int)) != 0) DwmSetWindowAttribute(form.Handle, 19, ref on, sizeof(int)); } catch { }
    }

    private static void Scroll(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is ScrollableControl { AutoScroll: true } or TextBoxBase or ListBox or ListView or TreeView) Scrollbar(c);
            Scroll(c);
        }
    }

    public static void Scrollbar(Control c)
    {
        if (!Supported) return;
        void Apply() { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } }
        if (c.IsHandleCreated) Apply();
        c.HandleCreated += (_, _) => Apply();
    }
}
