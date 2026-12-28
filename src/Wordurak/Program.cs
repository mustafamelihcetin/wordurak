using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Wordurak.Core;
using Wordurak.Ui;
using Velopack;
using Wordurak.Win32;

namespace Wordurak;

internal static class Program
{
    /// <summary>"0.1.0"</summary>
    public static string Version { get; } = typeof(Program).Assembly.GetName().Version!.ToString(3);

    [STAThread]
    private static void Main(string[] args)
    {
        // İlk satır olmalı: kurulum ve kaldırma sırasında program bununla çağrılır ve burada biter.
        VelopackApp.Build()
            .SetAutoApplyOnStartup(false) // çalışan kopya varken kurulmasın; aşağıda kilitten sonra kurulur
            .OnBeforeUninstallFastCallback(_ => RemoveAutostart())
            .Run();

        var folder = DataFolder();
        var crash = new CrashReport(folder);
        // Hata penceresi çıkarmıyoruz; bir sonraki açılışta Ayarlar'da tek satırla söylenir.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            crash.Write(e.ExceptionObject, Version, RuntimeInformation.OSDescription,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), DateTimeOffset.UtcNow);
            Environment.Exit(1);
        };

        using var single = SingleInstance.Claim(InstanceName(folder));
        if (single is null)
            return;

        // Küçük ve durağan iki pencere için ekran kartı belleği ayırtma, oyunla paylaşılmasın.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var book = WordBook.Load();
        var store = new ProgressStore(folder, TimeProvider.System);
        Progress progress;
        try
        {
            progress = store.Load();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Programın tek ileti kutusu: boş ilerlemeyle sürmek kaydın üstüne yazardı, sessizce
            // kapanmak da "açılmıyor" gibi görünürdü.
            MessageBox.Show(
                $"İlerleme kaydın okunamadı, bu yüzden program açılmadı. Kaydın duruyor.\n\nKlasör: {folder}\n\n"
                + "Dosyayı başka bir program kullanıyor olabilir. Biraz sonra yeniden dene.",
                "Wordurak", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var session = new Session(book, progress, store.Save, TimeProvider.System);

        // Önceki açılışta inmiş sürüm şimdi kurulur; pencere daha açılmadı, kimse bölünmez.
        var feed = new GithubFeed();
        var updates = new Updates(feed, () => session.Settings.AutoUpdate, TimeProvider.System, args.Contains(GithubFeed.AfterUpdate));
        if (updates.MayInstall)
        {
            if (feed.InstallAfterExit(restart: true))
                return;
            updates.InstallFailed();
        }

        var autostart = new Autostart(Autostart.RunKey, Environment.ProcessPath!, mayWrite: CustomFolder is null);
        autostart.FollowExe();

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var companion = new Companion(book, session, autostart, crash, updates, feed.InstallAfterExit);
        app.SessionEnding += (_, _) => companion.Finish();
        companion.Start();
        if (args.Contains(GithubFeed.ShowSettings))
            companion.OpenWindow();
        single.OnReopened(() => app.Dispatcher.BeginInvoke(companion.OpenWindow));
        app.Run();
    }

    /// <summary>Kaldırılan programın başlangıç kaydı kalmasın. Başka kopyaya ait kayda dokunulmaz.</summary>
    private static void RemoveAutostart()
    {
        var autostart = new Autostart(Autostart.RunKey, Environment.ProcessPath!, mayWrite: true);
        if (autostart.IsEnabled)
            autostart.IsEnabled = false;
    }

    /// <summary>Gerçek ilerlemeye ve Windows başlangıç kaydına dokunmadan denemek için.</summary>
    private static string? CustomFolder =>
        Environment.GetEnvironmentVariable("WORDURAK_DATA_DIR") is { Length: > 0 } custom ? custom : null;

    private static string DataFolder() => Path.GetFullPath(
        CustomFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Wordurak"));

    /// <summary>Aynı veri klasörüne iki kopya yazmasın; ayrı klasörle deneme kopyası çalışabilsin.</summary>
    private static string InstanceName(string folder) =>
        @"Local\Wordurak-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder.ToUpperInvariant())))[..16];
}
