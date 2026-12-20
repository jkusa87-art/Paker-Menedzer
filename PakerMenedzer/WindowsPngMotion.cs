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

    public static void Bind(PictureBox icon, string id, string[]? urls)
    {
        if (ApprovedPngMotion.Sources(id, urls) == null) return;
        CancellationTokenSource? active = null;
        byte[][]? cached = null;
        void Stop(object? sender, EventArgs e) => active?.Cancel();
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
                var bytes = cached ?? await ApprovedPngMotion.LoadAsync(id, urls, cts.Token);
                if (bytes == null || cts.IsCancellationRequested || icon.IsDisposed || !icon.Visible || !Allowed()) return;
                cached = bytes;
                foreach (var frame in bytes)
                {
                    using var stream = new MemoryStream(frame, false);
                    using var image = Image.FromStream(stream, false, true);
                    if (image.Width != ApprovedPngMotion.FrameSize || image.Height != ApprovedPngMotion.FrameSize) return;
                    images.Add(new Bitmap(image));
                }
                still = icon.Image;
                foreach (var frame in images)
                {
                    if (cts.IsCancellationRequested || icon.IsDisposed || !icon.Visible || !owner.ContainsFocus || !Allowed()) break;
                    icon.Image = frame;
                    await Task.Delay(ApprovedPngMotion.DelayMs, cts.Token);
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
        icon.MouseEnter += Play;
        icon.MouseLeave += Stop;
        icon.Disposed += Stop;
        icon.VisibleChanged += (_, _) => { if (!icon.Visible) active?.Cancel(); };
    }
}
