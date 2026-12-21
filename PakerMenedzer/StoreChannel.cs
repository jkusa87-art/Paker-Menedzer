using System.Diagnostics;
namespace PakerMenedzer;

internal static class StoreChannel
{
#if PAKER_STORE
    internal static bool Active => true;
#else
    internal static bool Active => false;
#endif

    // Only reviewed product IDs. A reservation alone is not a public listing.
    internal static string? Product(string id) => id switch
    {
        "paker" => "9NNGTRHJCNMQ",
        "pdf-reader" => "9P5SSN0FFCNV",
        "print-to-pdf" => "9NG607LMFVL6",
        _ => null
    };

    internal static void Open(string id)
    {
        var product = Product(id) ?? throw new ArgumentException(nameof(id));
        try { Process.Start(new ProcessStartInfo("ms-windows-store://pdp/?productid=" + product) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception)
        {
            Process.Start(new ProcessStartInfo("https://apps.microsoft.com/detail/" + product) { UseShellExecute = true });
        }
    }
}
