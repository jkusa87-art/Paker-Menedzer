using System.Drawing;
using System.Runtime.InteropServices;
using Paker.Security;

namespace PakerMenedzer;

internal static class WindowsPngMotion
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);
    private static bool Allowed() => !SystemInformation.HighContrast &&
        SystemParametersInfo(0x1042, 0, out var enabled, 0) && enabled != 0;

    public static void Bind(Control tile, PictureBox icon, string id, string[]? urls, IconMotion? motion)
    {
        bool strip = ApprovedPngMotion.Sources(id, urls) == null;
        if (strip && ApprovedPngMotion.Strip(id, motion) == null) return;
        CancellationTokenSource? active = null;
        byte[][]? cached = null;
        void Stop(object? sender, EventArgs e) => active?.Cancel();
        // cały kafel jak na stronie; przejście między napisem a przyciskiem to nadal ten sam kafel
        bool Inside() => !tile.IsDisposed && tile.IsHandleCreated && tile.ClientRectangle.Contains(tile.PointToClient(Cursor.Position));
        void Leave(object? sender, EventArgs e) { if (!Inside()) active?.Cancel(); }
        async void Play(object? sender, EventArgs e)
        {
            if (active != null || icon.IsDisposed || !icon.Visible || icon.Image == null || !Allowed()) return;
            var owner = icon.FindForm();
            if (owner == null || !owner.ContainsFocus) return;
            using var cts = new CancellationTokenSource();
            active = cts;
            owner.Deactivate += Stop;
            Image? still = null;
            var images = new List<Bitmap>();
            try
            {
                var bytes = cached ?? (strip ? await ApprovedPngMotion.LoadStripAsync(id, motion, cts.Token) is { } one ? new[] { one } : null : await ApprovedPngMotion.LoadAsync(id, urls, cts.Token));
                if (bytes == null || cts.IsCancellationRequested || icon.IsDisposed || !icon.Visible || !Allowed()) return;
                cached = bytes;
                foreach (var frame in bytes)
                {
                    using var stream = new MemoryStream(frame, false);
                    using var image = Image.FromStream(stream, false, true);
                    if (strip)
                    {
                        int side = ApprovedPngMotion.StripSide;
                        for (int i = 0; i < motion!.Ms!.Length; i++)
                        {
                            var cell = new Bitmap(side, side);
                            images.Add(cell);
                            using var g = Graphics.FromImage(cell);
                            g.DrawImage(image, new Rectangle(0, 0, side, side), new Rectangle(i * side, 0, side, side), GraphicsUnit.Pixel);
                        }
                        break;
                    }
                    if (image.Width != ApprovedPngMotion.FrameSize || image.Height != ApprovedPngMotion.FrameSize) return;
                    images.Add(new Bitmap(image));
                }
                still = icon.Image;
                // animacje w pasku klatek kręcą się, dopóki mysz jest na kaflu (jak na stronie); pięcioklatkowe idą raz
                for (int i = 0; i < images.Count; i = strip ? (i + 1) % images.Count : i + 1)
                {
                    if (cts.IsCancellationRequested || icon.IsDisposed || !icon.Visible || !owner.ContainsFocus || !Allowed()) break;
                    icon.Image = images[i];
                    await Task.Delay(strip ? motion!.Ms![i] : ApprovedPngMotion.DelayMs, cts.Token);
                }
            }
            catch { }
            finally
            {
                if (!icon.IsDisposed && images.Any(i => ReferenceEquals(i, icon.Image))) icon.Image = still;
                foreach (var image in images) image.Dispose();
                owner.Deactivate -= Stop;
                active = null;
            }
        }
        void Watch(Control c)
        {
            c.MouseEnter += Play; c.MouseLeave += Leave;
            foreach (Control child in c.Controls) Watch(child);
        }
        Watch(tile);
        icon.Disposed += Stop;
        icon.VisibleChanged += (_, _) => { if (!icon.Visible) active?.Cancel(); };
    }
}
