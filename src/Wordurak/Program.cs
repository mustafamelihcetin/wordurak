using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Wordurak.Core;
using Wordurak.Ui;

namespace Wordurak;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var folder = DataFolder();
        // Hata penceresi çıkarmıyoruz; sorun yaşayan kişi bu dosyayı bize iletebilir.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            WriteError(folder, e.ExceptionObject);
            Environment.Exit(1);
        };

        using var single = new Mutex(initiallyOwned: true, MutexName(folder), out var isFirst);
        if (!isFirst)
            return;

        // Küçük ve durağan iki pencere için ekran kartı belleği ayırtma, oyunla paylaşılmasın.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var book = WordBook.Load();
        var store = new ProgressStore(folder, TimeProvider.System);
        var session = new Session(book, store.Load(), store.Save, TimeProvider.System);

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var companion = new Companion(book, session);
        companion.Start();
        app.Run();
    }

    /// <summary>WORDURAK_DATA_DIR, gerçek ilerlemeye dokunmadan denemek içindir.</summary>
    private static string DataFolder() => Path.GetFullPath(
        Environment.GetEnvironmentVariable("WORDURAK_DATA_DIR") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Wordurak"));

    /// <summary>Aynı veri klasörüne iki kopya yazmasın; ayrı klasörle deneme kopyası çalışabilsin.</summary>
    private static string MutexName(string folder) =>
        @"Local\Wordurak-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder.ToUpperInvariant())))[..16];

    private static void WriteError(string folder, object error)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "last-error.txt"), $"{DateTimeOffset.UtcNow:u}\n{error}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Klasöre yazılamıyorsa bildirecek başka sessiz yer yok.
        }
    }
}
