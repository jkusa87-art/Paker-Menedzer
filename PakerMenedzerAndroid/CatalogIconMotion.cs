using Android.App;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using Paker.Security;

namespace PakerMenedzer.Droid;

internal static class CatalogIconMotion
{
    public static void Bind(Activity activity, ImageView icon, string? url, Func<bool> foreground)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(28) || IconMotion.PreviewUri(url) == null) return;
        CancellationTokenSource? active = null;
        byte[]? cached = null;
        bool Allowed() => foreground() && !activity.IsDestroyed && icon.IsAttachedToWindow &&
            Android.Provider.Settings.Global.GetFloat(activity.ContentResolver, "animator_duration_scale", 1f) > 0;
        void Stop() => active?.Cancel();
        async void Play()
        {
            if (active != null || !Allowed() || icon.Drawable == null) return;
            using var cts = new CancellationTokenSource();
            active = cts;
            Drawable? still = null;
            AnimatedImageDrawable? animated = null;
            Drawable? decoded = null;
            try
            {
                var bytes = cached ?? await IconMotion.LoadAsync(url, cts.Token);
                if (bytes == null || cts.IsCancellationRequested || !Allowed()) return;
                cached = bytes;
                using var buffer = Java.Nio.ByteBuffer.Wrap(bytes);
                using var source = ImageDecoder.CreateSource(buffer);
                decoded = ImageDecoder.DecodeDrawable(source);
                if (decoded is not AnimatedImageDrawable motion) return;
                animated = motion;
                still = icon.Drawable;
                icon.SetImageDrawable(animated);
                animated.Start();
                // Poll foreground cheaply, so background/setting changes do not leave animation running.
                for (int i = 0; i < 16 && Allowed(); i++) await Task.Delay(100, cts.Token);
            }
            catch { }
            finally
            {
                animated?.Stop();
                if (!activity.IsDestroyed && animated != null && ReferenceEquals(icon.Drawable, animated)) icon.SetImageDrawable(still);
                decoded?.Dispose();
                active = null;
            }
        }
        icon.Touch += (_, e) =>
        {
            if (e.Event?.ActionMasked == MotionEventActions.Down) Play();
            else if (e.Event?.ActionMasked == MotionEventActions.Cancel) Stop();
            e.Handled = false; // Preserve parent card click/long-click behaviour.
        };
        icon.Hover += (_, e) =>
        {
            if (e.Event?.ActionMasked == MotionEventActions.HoverEnter) Play();
            else if (e.Event?.ActionMasked == MotionEventActions.HoverExit) Stop();
            e.Handled = false;
        };
        icon.FocusChange += (_, e) => { if (e.HasFocus) Play(); else Stop(); };
        icon.ViewDetachedFromWindow += (_, _) => Stop();
    }
}
