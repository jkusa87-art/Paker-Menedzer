using Android.App;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using Paker.Security;

namespace PakerMenedzer.Droid;

internal static class AndroidPngMotion
{
    public static void Bind(Activity activity, ImageView icon, string id, string[]? urls, IconMotion? motion, Func<bool> foreground)
    {
        bool strip = ApprovedPngMotion.Sources(id, urls) == null;
        if (strip && ApprovedPngMotion.Strip(id, motion) == null) return;
        CancellationTokenSource? active = null;
        byte[][]? cached = null;
        bool Allowed() => foreground() && !activity.IsDestroyed && icon.IsAttachedToWindow &&
            Android.Provider.Settings.Global.GetFloat(activity.ContentResolver, "animator_duration_scale", 1f) > 0;
        void Stop() => active?.Cancel();
        async void Play()
        {
            if (active != null || !Allowed() || icon.Drawable == null) return;
            using var cts = new CancellationTokenSource();
            active = cts;
            Drawable? still = null;
            var images = new List<Bitmap>();
            var displayed = false;
            try
            {
                var bytes = cached ?? (strip ? await ApprovedPngMotion.LoadStripAsync(id, motion, cts.Token) is { } one ? new[] { one } : null : await ApprovedPngMotion.LoadAsync(id, urls, cts.Token));
                if (bytes == null || cts.IsCancellationRequested || !Allowed()) return;
                cached = bytes;
                foreach (var frame in bytes)
                {
                    var bmp = BitmapFactory.DecodeByteArray(frame, 0, frame.Length);
                    if (bmp == null) return;
                    if (strip)
                    {
                        int side = ApprovedPngMotion.StripSide;
                        for (int i = 0; i < motion!.Ms!.Length; i++) images.Add(Bitmap.CreateBitmap(bmp, i * side, 0, side, side)!);
                        bmp.Dispose();
                        break;
                    }
                    images.Add(bmp);
                    if (bmp.Width != ApprovedPngMotion.FrameSize || bmp.Height != ApprovedPngMotion.FrameSize) return;
                }
                still = icon.Drawable;
                for (int i = 0; i < images.Count; i++)
                {
                    if (cts.IsCancellationRequested || !Allowed()) break;
                    icon.SetImageBitmap(images[i]);
                    displayed = true;
                    await Task.Delay(strip ? motion!.Ms![i] : ApprovedPngMotion.DelayMs, cts.Token);
                }
            }
            catch { }
            finally
            {
                if (displayed && !activity.IsDestroyed) icon.SetImageDrawable(still);
                foreach (var bmp in images) bmp.Dispose();
                active = null;
            }
        }
        icon.Touch += (_, e) =>
        {
            if (e.Event?.ActionMasked == MotionEventActions.Down) Play();
            else if (e.Event?.ActionMasked == MotionEventActions.Cancel) Stop();
            e.Handled = true; // dotknięcie ikony tylko ją ożywia; rozwinięcie karty przebudowałoby listę i przerwało animację
        };
        icon.Hover += (_, e) =>
        {
            if (e.Event?.ActionMasked == MotionEventActions.HoverEnter) Play();
            else if (e.Event?.ActionMasked == MotionEventActions.HoverExit) Stop();
            e.Handled = false;
        };
        icon.ViewDetachedFromWindow += (_, _) => Stop();
    }
}
