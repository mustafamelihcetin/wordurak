using System.Text.RegularExpressions;

namespace Wordurak.Core;

/// <summary>
/// Beklenmeyen kapanışın kaydı: kullanıcı isterse bize iletir, kendiliğinden hiçbir yere gitmez. Dosyanın
/// varlığı "son seferde kapandı, daha görülmedi" demektir.
/// </summary>
public sealed class CrashReport(string folder)
{
    public string File { get; } = Path.Combine(folder, "last-error.txt");

    public bool IsWaiting => System.IO.File.Exists(File);

    public void Write(object error, string programVersion, string windowsVersion, string userFolder, DateTimeOffset now)
    {
        // Klasör adı çoğu bilgisayarda kişinin adıdır; dosya herkese açık bir sayfaya eklenebilir.
        // Önce bilinen yol, sonra kısa ad (MUSTAF~1) ve eğik çizgi gibi öteki yazımlar silinir.
        var details = error.ToString()!;
        if (userFolder.Length > 0)
            details = details.Replace(userFolder, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        details = Regex.Replace(details, @"[a-z]:[\\/]+Users[\\/]+[^\\/\r\n'"":]+", "%USERPROFILE%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        try
        {
            Directory.CreateDirectory(folder);
            System.IO.File.WriteAllText(File, $"{now.ToUniversalTime():u}\nWordurak {programVersion}\n{windowsVersion}\n\n{details}\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Klasöre yazılamıyorsa bildirecek başka sessiz yer yok.
        }
    }

    /// <summary>Kullanıcı satırı kapattı. Dosya silinmez, sonradan bakmak isteyen bulur.</summary>
    public void Dismiss()
    {
        try
        {
            System.IO.File.Move(File, Path.Combine(folder, "last-error.seen.txt"), overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Satır bir sonraki açılışta yeniden çıkar.
        }
    }
}
