using System.ComponentModel;
using System.Diagnostics;

namespace Wordurak.Win32;

/// <summary>Kullanıcı tıklayınca başka programda açılan yerler. Wordurak'ın kendisi ağa çıkmaz.</summary>
internal static class Links
{
    public const string Releases = "https://github.com/mustafamelihcetin/wordurak/releases";
    public const string Issues = "https://github.com/mustafamelihcetin/wordurak/issues";

    /// <summary>Windows'un masaüstü İngilizce sesi, İngilizce (ABD) dil paketiyle gelir.</summary>
    public const string LanguageSettings = "ms-settings:regionlanguage";

    // Tam yol: yalnız ad verilseydi Windows önce exe'nin yanındaki explorer.exe'ye bakardı.
    private static readonly string Explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    public static void Open(string address) => Start(new ProcessStartInfo(address) { UseShellExecute = true });

    public static void ShowInFolder(string file) => Start(new ProcessStartInfo(Explorer, $"/select,\"{file}\""));

    private static void Start(ProcessStartInfo info)
    {
        try
        {
            Process.Start(info)?.Dispose();
        }
        catch (Win32Exception)
        {
            // Bu tür adresi açacak program yok.
        }
    }
}
