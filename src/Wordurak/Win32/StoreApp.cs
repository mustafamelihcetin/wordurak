using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.Storage;
using Wordurak.Core;

namespace Wordurak.Win32;

/// <summary>Yalnız Microsoft Store derlemesinde bulunan parçalar.</summary>
internal static class StoreApp
{
    /// <summary>Pakete ait gerçek klasör. %AppData% pakette başka yere yönlendirilir; kayıt ikiye bölünmesin.</summary>
    public static string DataFolder { get; } = ApplicationData.Current.LocalFolder.Path;
}

/// <summary>Güncellemeyi Store yapar; program ağa bağlanmaz.</summary>
internal sealed class StoreFeed : IUpdateFeed
{
    public bool CanUpdate => false;
    public string? Downloaded => null;
    public Task<string?> Find() => Task.FromResult<string?>(null);
    public Task Download() => Task.CompletedTask;
}

/// <summary>Paketli programın başlangıç görevi; manifestte kapalı tanımlıdır.</summary>
internal sealed class StoreAutostart : IAutostart
{
    private const string TaskId = "WordurakStartup";

    public bool IsAllowed =>
        Use(task => Task.FromResult(task.State is not (StartupTaskState.DisabledByUser or StartupTaskState.DisabledByPolicy)));

    public bool IsEnabled
    {
        get => Use(task => Task.FromResult(task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy));
        set => Use(async task =>
        {
            if (!value)
                task.Disable();
            else if (task.State == StartupTaskState.DisabledByUser)
                // Görev Yöneticisi'nden kapatılanı yalnız kullanıcı yeniden açabilir.
                Links.Open("ms-settings:startupapps");
            else
                await task.RequestEnableAsync();
            return true;
        });
    }

    /// <summary>Beklerken arayüz iş parçacığı kilitlenmesin diye havuzda çalışır.</summary>
    private static bool Use(Func<StartupTask, Task<bool>> action)
    {
        try
        {
            return Task.Run(async () => await action(await StartupTask.GetAsync(TaskId))).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or ArgumentException)
        {
            return false; // ilke engelledi; anahtar kapalı görünür
        }
    }
}
