using Microsoft.Win32;

namespace Wordurak.Win32;

/// <summary>"Windows ile başlat": yalnız bu kullanıcının Run anahtarına yazar.</summary>
internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Wordurak";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>Exe taşındıysa eski yolu gösteren kayıt kapalı sayılır; yeniden açılınca düzelir.</summary>
    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) as string == Command;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
                key.SetValue(ValueName, Command);
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
