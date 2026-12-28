using System.Reflection;
using Velopack;
using Velopack.Sources;
using Wordurak.Core;

namespace Wordurak.Win32;

/// <summary>
/// Sürümleri GitHub'dan alır ve Velopack ile kurar. İstekte kullanıcıya ait bir bilgi yoktur; GitHub, her web
/// sayfası gibi bağlanan IP adresini görür.
/// </summary>
internal sealed class GithubFeed : IUpdateFeed
{
    /// <summary>Güncellemeden sonra yeniden açılan kopyaya verilir; kurulamayan sürüm açılışı döngüye sokmasın.</summary>
    public const string AfterUpdate = "--after-update";

    /// <summary>Kullanıcı "Şimdi kur" dediyse sonucu görsün diye ayarlar yeniden açılır.</summary>
    public const string ShowSettings = "--show-settings";

    private readonly UpdateManager _manager;
    private UpdateInfo? _found;

    public GithubFeed()
    {
        // Adres derlemede sabitlenir; çalışırken değiştirilemez. Yalnız kurulum denemesi başka klasör verir.
        var address = typeof(GithubFeed).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "UpdateSource").Value!;
        // GitHub'ın API'si aynı IP adresine saatte 60 istek verir ve o adresi bir mahalle paylaşıyor olabilir;
        // sürüm dosyalarının indirildiği adreste böyle bir sınır yoktur.
        _manager = address.StartsWith("https://", StringComparison.Ordinal)
            ? new UpdateManager(new SimpleWebSource(address + "/releases/latest/download", new PlainDownloader()))
            : new UpdateManager(address);
    }

    public bool CanUpdate => _manager.IsInstalled;

    public string? Downloaded => CanUpdate ? _manager.UpdatePendingRestart?.Version.ToString() : null;

    public async Task<string?> Find()
    {
        _found = await _manager.CheckForUpdatesAsync();
        return _found?.TargetFullRelease.Version.ToString();
    }

    public Task Download() => _manager.DownloadUpdatesAsync(_found!);

    /// <summary>Program kapanınca indirilen sürümü kurar.</summary>
    /// <returns>Kurucu başlatılamadıysa false; o zaman program kapanmamalı.</returns>
    public bool InstallAfterExit(bool restart, bool showSettings = false)
    {
        try
        {
            string[] arguments = showSettings ? [AfterUpdate, ShowSettings] : [AfterUpdate];
            _manager.WaitExitThenApplyUpdates(null, silent: true, restart, arguments);
            return true;
        }
        // Güvenlik programı kurucuyu silmiş ya da engellemiş olabilir; eski sürüm çalışmayı sürdürür.
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Velopack adrese kurulu sürümü ve işlemci türünü ekler; GitHub bunları kullanmaz, gönderilmez.</summary>
    private sealed class PlainDownloader : HttpClientFileDownloader
    {
        public override Task<string> DownloadString(string url, IDictionary<string, string>? headers = null, double timeout = 30) =>
            base.DownloadString(url.Split('?')[0], headers, timeout);
    }
}
