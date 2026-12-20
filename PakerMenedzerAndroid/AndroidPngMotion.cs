using Android.App;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using Paker.Security;

namespace PakerMenedzer.Droid;

internal static class AndroidPngMotion
{
    public static void Bind(Activity activity, ImageView icon, string id, string[]? urls, Func<bool> foreground)
    {
        if (ApprovedPngMotion.Sources(id, urls) == null) return;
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
                var bytes = cached ?? await ApprovedPngMotion.LoadAsync(id, urls, cts.Token);
                if (bytes == null || cts.IsCancellationRequested || !Allowed()) return;
                cached = bytes;
                foreach (var frame in bytes)
                {
                    var bmp = BitmapFactory.DecodeByteArray(frame, 0, frame.Length);
                    if (bmp == null) return;
                    images.Add(bmp);
                    if (bmp.Width != ApprovedPngMotion.FrameSize || bmp.Height != ApprovedPngMotion.FrameSize) return;
                }
                still = icon.Drawable;
                foreach (var bmp in images)
                {
                    if (cts.IsCancellationRequested || !Allowed()) break;
                    icon.SetImageBitmap(bmp);
                    displayed = true;
                    await Task.Delay(ApprovedPngMotion.DelayMs, cts.Token);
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
            e.Handled = false;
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
