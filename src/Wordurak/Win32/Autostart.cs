using System.Security;
using Microsoft.Win32;

namespace Wordurak.Win32;

/// <summary>"Windows ile başlat" anahtarı.</summary>
internal interface IAutostart
{
    /// <summary>Kaydın gerçek durumu. Yazma engellenirse atama sessizce boşa gider; okuyan bunu görür.</summary>
    bool IsEnabled { get; set; }

    /// <summary>Açılabilir mi: deneme kopyası değil ve kullanıcı ya da şirket Windows'tan kapatmamış.</summary>
    bool IsAllowed { get; }
}

/// <summary>"Windows ile başlat": yalnız bu kullanıcının Run anahtarına yazar.</summary>
/// <param name="keyPath">HKEY_CURRENT_USER altındaki anahtar.</param>
/// <param name="mayWrite">Deneme kopyasında false: gerçek kaydın yerini değiştirmesin.</param>
internal sealed class Autostart(string keyPath, string exePath, bool mayWrite) : IAutostart
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Wordurak";

    private readonly string _command = $"\"{exePath}\"";

    public bool IsAllowed => mayWrite;

    public bool IsEnabled
    {
        get => Read() == _command;
        set
        {
            if (!mayWrite)
                return;
            Try(() =>
            {
                using var key = Registry.CurrentUser.CreateSubKey(keyPath);
                if (value)
                    key.SetValue(ValueName, _command);
                else
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
                return true;
            });
        }
    }

    /// <summary>
    /// Exe taşındıysa kayıt yeni yerini gösterir. Kayıt yoksa kullanıcı istememiştir, eklenmez. Kayıttaki dosya
    /// duruyorsa o başka bir kopyadır (denemek için açılan taşınabilir kopya kurulu olanın yerini almasın).
    /// </summary>
    public void FollowExe()
    {
        if (Read() is { } saved && saved != _command && !File.Exists(saved.Trim('"')))
            IsEnabled = true;
    }

    private string? Read() => Try(() =>
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath);
        return key?.GetValue(ValueName) as string;
    });

    /// <summary>Kayıt defterini şirket ilkesi ya da güvenlik programı kapatmış olabilir; program yine çalışır.</summary>
    private static T? Try<T>(Func<T> access)
    {
        try
        {
            return access();
        }
        catch (Exception e) when (e is IOException or SecurityException or UnauthorizedAccessException)
        {
            return default;
        }
    }
}
