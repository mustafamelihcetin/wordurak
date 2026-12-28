using System.Text.Json;

namespace Wordurak.Core;

/// <summary>İlerlemeyi tek JSON dosyasında tutar; bir önceki sürüm yedek olarak yanında durur.</summary>
public sealed class ProgressStore(string folder, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    // En çok 4,75 saniye bekler.
    private const int LoadAttempts = 20;
    private static readonly TimeSpan LoadRetryDelay = TimeSpan.FromMilliseconds(250);

    private const int LastSoundYear = 2200;

    private readonly string _file = Path.Combine(folder, "progress.json");
    private readonly string _backup = Path.Combine(folder, "progress.backup.json");
    private readonly string _temp = Path.Combine(folder, "progress.tmp");

    /// <summary>
    /// Kayıt yoksa ya da ikisi de kullanılamıyorsa boş ilerleme döner. Bozuk dosyalar ve başka şema
    /// sürümüyle yazılmış olanlar adı değiştirilerek saklanır.
    /// Dosya okunamıyorsa (açılışta virüs tarayıcısı ya da eşitleme tutuyor olabilir) kısa süre bekler,
    /// sonra hata fırlatır: boş başlamak sağlam kaydın üstüne yazardı.
    /// </summary>
    public Progress Load()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.CreateDirectory(folder);
                return Read(_file) ?? Read(_backup) ?? new Progress();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && attempt < LoadAttempts)
            {
                Thread.Sleep(LoadRetryDelay);
            }
        }
    }

    /// <summary>
    /// GitHub sürümünden Store sürümüne geçenin ilerlemesini bir kez taşır. Eski dosyaya dokunulmaz.
    /// Kopyalanamazsa hata fırlatır: boş başlansaydı taşıma fırsatı bir daha gelmezdi.
    /// </summary>
    public static void CopyOnce(string from, string to)
    {
        // Ana dosya eksik ya da bozuk olabilir; hangisinin sağlam olduğuna Load karar verir.
        string[] names = ["progress.backup.json", "progress.json"];
        var found = names.Where(name => File.Exists(Path.Combine(from, name))).ToList();
        if (found.Count == 0 || names.Any(name => File.Exists(Path.Combine(to, name))))
            return;
        Directory.CreateDirectory(to);
        foreach (var name in found)
            File.Copy(Path.Combine(from, name), Path.Combine(to, name + ".new"), overwrite: true);
        foreach (var name in found)
            File.Move(Path.Combine(to, name + ".new"), Path.Combine(to, name));
    }

    public void Save(Progress progress)
    {
        progress.Version = Progress.CurrentVersion;
        using (var stream = new FileStream(_temp, FileMode.Create, FileAccess.Write))
        {
            JsonSerializer.Serialize(stream, progress, Json);
            stream.Flush(flushToDisk: true);
        }

        if (File.Exists(_file))
            File.Replace(_temp, _file, _backup);
        else
            File.Move(_temp, _file);
    }

    private Progress? Read(string path)
    {
        if (!File.Exists(path))
            return null;
        var problem = "corrupt";
        try
        {
            var progress = JsonSerializer.Deserialize<Progress>(File.ReadAllBytes(path));
            if (IsSound(progress))
                return progress;
            if (progress is not null && progress.Version != Progress.CurrentVersion)
                problem = "other-version";
        }
        catch (JsonException)
        {
            // Aşağıda bozuk dosya olarak saklanıyor.
        }

        // Yerinde bırakılsaydı bir sonraki kayıt onu sağlam yedeğin üstüne taşırdı.
        var stamp = clock.GetUtcNow().ToString("yyyyMMdd-HHmmssfff");
        File.Move(path, Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(path)}.{problem}-{stamp}.json"));
        return null;
    }

    private static bool IsSound(Progress? progress) =>
        progress is { Version: Progress.CurrentVersion, Words: not null }
        && IsSound(progress.CurrentSince) && IsSound(progress.SteadyTime) && IsSound(progress.LastClock)
        && progress.Words.Values.All(entry => entry is { Step: >= 1 and <= Scheduler.LastStep }
            && IsSound(entry.Introduced ?? default) && IsSound(entry.LastShown) && IsSound(entry.Due) && IsSound(entry.WaitFrom)
            && IsSound(entry.DueIfClockStaysBehind ?? default) && !(entry.DueOn?.Year > LastSoundYear));

    /// <summary>Takvimin sonundaki tarihe gün eklenemez; böyle bir kayıt her açılışta programı düşürürdü.</summary>
    private static bool IsSound(DateTimeOffset time) => time.Year <= LastSoundYear;
}
