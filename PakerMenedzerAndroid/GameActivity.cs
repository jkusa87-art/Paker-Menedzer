using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Webkit;
using Android.Widget;
using Uri = Android.Net.Uri;

namespace PakerMenedzer.Droid;

/// <summary>Gry z zakładki „Rozrywka” – ta sama strona co na jkusa87-art.github.io/gry, ale z kopii wbudowanej w aplikację (działa bez internetu).</summary>
[Activity(Label = "@string/games_name", Exported = true, Theme = "@style/GameTheme",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout |
                           ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden |
                           ConfigChanges.UiMode | ConfigChanges.Density)]
public class GameActivity : Activity
{
    private const string Origin = "https://appassets.androidplatform.net";
    private WebView _web = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Window!.AddFlags(WindowManagerFlags.KeepScreenOn);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) Window.SetDecorFitsSystemWindows(false);

        var game = Intent?.GetStringExtra("game") ?? "";
        if (!Paker.Security.ReleaseIntegrity.IsId(game)) game = "";
        _web = new WebView(this);
        var s = _web.Settings;
        s.JavaScriptEnabled = true;
        s.DomStorageEnabled = true;
        s.AllowFileAccess = false;
        s.AllowContentAccess = false;
        s.SetSupportZoom(false);
        s.BuiltInZoomControls = false;
        s.MediaPlaybackRequiresUserGesture = false;
        s.TextZoom = 100;
        _web.SetBackgroundColor(Android.Graphics.Color.ParseColor("#17171A"));
        _web.SetWebViewClient(new Client(this));
        _web.SetWebChromeClient(new WebChromeClient());

        var frame = new FrameLayout(this);
        frame.SetBackgroundColor(Android.Graphics.Color.ParseColor("#17171A"));
        frame.AddView(_web, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        frame.SetOnApplyWindowInsetsListener(new InsetsListener());
        SetContentView(frame);

        _web.LoadUrl(Origin + "/gry/index.html" + (game.Length > 0 ? "#" + game : ""));
    }

    public override void OnBackPressed()
    {
        if (_web.CanGoBack()) { _web.GoBack(); return; }
#pragma warning disable CA1422
        base.OnBackPressed();
#pragma warning restore CA1422
    }

    protected override void OnPause() { _web.OnPause(); base.OnPause(); }
    protected override void OnResume() { base.OnResume(); _web.OnResume(); }
    protected override void OnDestroy() { _web.Destroy(); base.OnDestroy(); }

    private sealed class Client : WebViewClient
    {
        private readonly GameActivity _a;
        public Client(GameActivity a) => _a = a;

        public override WebResourceResponse? ShouldInterceptRequest(WebView? view, IWebResourceRequest? request)
        {
            var url = request?.Url;
            if (url == null || url.Host != "appassets.androidplatform.net" || url.Scheme != "https") return NotFound();
            var path = Uri.Decode(url.Path ?? "/") ?? "/";
            // bez service workera – wszystko i tak jest w aplikacji
            if (path.Contains("..") || !path.StartsWith("/gry/") || path.EndsWith("/sw.js")) return NotFound();
            try
            {
                var asset = path[1..];
                if (asset.EndsWith("/")) asset += "index.html";
                var stream = _a.Assets!.Open(asset);
                var mime = Mime(asset);
                return new WebResourceResponse(mime, mime.StartsWith("text") || mime.Contains("json") || mime.Contains("javascript") ? "utf-8" : null, stream);
            }
            catch { return NotFound(); }
        }

        public override bool ShouldOverrideUrlLoading(WebView? view, IWebResourceRequest? request)
        {
            var url = request?.Url?.ToString();
            if (url == null) return true;
            if (request?.Url?.Host == "appassets.androidplatform.net" && request.Url.Scheme == "https") return false;
            if (request?.HasGesture == true && SafeLinks.IsPublisherPage(url))
                try { _a.StartActivity(new Intent(Intent.ActionView, Uri.Parse(url))); } catch { }
            return true;
        }

        private static WebResourceResponse NotFound() =>
            new("text/plain", "utf-8", 404, "Not Found", null, new MemoryStream(Array.Empty<byte>()));

        private static string Mime(string p) => Path.GetExtension(p).ToLowerInvariant() switch
        {
            ".html" => "text/html",
            ".js" or ".mjs" => "text/javascript",
            ".css" => "text/css",
            ".json" => "application/json",
            ".webmanifest" => "application/manifest+json",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".ico" => "image/x-icon",
            ".mp3" => "audio/mpeg",
            ".ogg" => "audio/ogg",
            ".wav" => "audio/wav",
            ".woff2" => "font/woff2",
            ".txt" => "text/plain",
            _ => "application/octet-stream",
        };
    }
}
