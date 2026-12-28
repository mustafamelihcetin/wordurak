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
        _manager = address.StartsWith("https://github.com/", StringComparison.Ordinal)
            ? new UpdateManager(new GithubSource(address, accessToken: null, prerelease: false))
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
}
