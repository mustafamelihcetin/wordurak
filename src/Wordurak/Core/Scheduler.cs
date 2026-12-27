namespace Wordurak.Core;

/// <summary>Hangi kelimenin ne zaman geleceği. Durum tutmaz; her şey <see cref="Progress"/> içindedir.</summary>
public static class Scheduler
{
    public const int LastStep = 7;

    /// <summary>Bu kadar kelimenin vakti gelmişse yenisi gelmez.</summary>
    public const int WaitingLimit = 5;

    /// <summary>"Bir kelime daha" bir günde en çok bu kadar denebilir.</summary>
    public const int ExtensionsPerDay = 5;

    /// <summary>
    /// Günde en çok bu kadar alıştırma. Olağan gün, yeni kelime sayısının 7 katıdır (her kelime 7 adım);
    /// biraz fazlası, ara verilince birikenleri sonraki günlere yayar.
    /// </summary>
    public static int ExercisesPerDay(Settings settings) => Math.Max(25, settings.NewWordsPerDay * 8);

    /// <summary>Bugün kaç kez "Bir kelime daha" dendi.</summary>
    public static int Extensions(Progress progress, DateOnly today) => progress.ExtendedOn == today ? progress.ExtendedCount : 0;

    /// <summary>Kelime bu adımı geçmeden karıştırılabilecek olanı tanıtılmaz.</summary>
    private const int LastEarlyStep = 3;

    private const int LongestWaitDays = 30;

    /// <summary>
    /// Şeritteki yerine gösterilecek kelime; yoksa null. Sıra:
    /// 1. vakti gelmiş ve vakti geldiğinden beri hiç gösterilmemiş olanlar,
    /// 2. sınırlar izin veriyorsa yeni kelime,
    /// 3. gösterilmiş ama yanıtlanmamış olanlar.
    /// 2 ile 3 yer değiştirseydi, kelimelere bakıp hiç yanıt vermeyen biri hep aynı iki kelimeyi
    /// görürdü: her biri diğerini "bekleyen" olarak geri çağırırdı.
    /// </summary>
    /// <param name="extensions">Bugünkü sınırların kaç kez genişletildiği.</param>
    public static Word? Next(WordBook book, Progress progress, DateTimeOffset now, TimeZoneInfo zone, int extensions)
    {
        var today = LocalDay(now, zone);
        if (!HasRoomToday(progress, today, extensions))
            return null;

        var waiting = book.Words
            .Where(w => progress.Words.TryGetValue(w.Text, out var entry) && !entry.Finished && entry.Due <= now)
            .ToList();
        var others = waiting
            .Where(w => w.Text != progress.CurrentWord)
            .OrderBy(w => progress.Words[w.Text].LastShown)
            .ToList();

        var unseen = others.Find(w => progress.Words[w.Text].LastShown < progress.Words[w.Text].Due);
        if (unseen is not null)
            return unseen;

        var newToday = progress.Words.Values.Count(p => p.Introduced is { } time && LocalDay(time, zone) == today);
        if (waiting.Count < WaitingLimit && newToday < progress.Settings.NewWordsPerDay + extensions)
        {
            var fresh = LevelCheck.NewWordOrder(book.Words, progress.Settings.Level)
                .FirstOrDefault(w => !progress.Words.ContainsKey(w.Text) && !w.Confusable.Any(s => IsEarly(progress, s)));
            if (fresh is not null)
                return fresh;
        }

        return others.FirstOrDefault();
    }

    /// <summary>
    /// "Devam" diyen kullanıcı için sıradaki kelime. Olağan sıra bitince 2. adımın 1 saatlik beklemesi
    /// aranmaz: o adım ısınmadır, sayılmaz. Az önce yapılan kelime ancak başka kelime kalmadıysa gelir.
    /// Sayılan adımlar (3 ve sonrası) gününden önce gelmez.
    /// </summary>
    public static Word? NextInTour(WordBook book, Progress progress, DateTimeOffset now, TimeZoneInfo zone, int extensions, Word? justDone)
    {
        if (Next(book, progress, now, zone, extensions) is { } next)
            return next;
        if (!HasRoomToday(progress, LocalDay(now, zone), extensions))
            return null;
        // Harfleri bugün yanlış dizilen kelimenin vakti yarının başıdır; o bekleme kısaltılmaz.
        var tomorrow = StartOfDay(now, 1, zone);
        return book.Words
            .Where(w => progress.Words.TryGetValue(w.Text, out var entry) && entry.Step == 2 && entry.Due > now && entry.Due != tomorrow)
            .OrderBy(w => w == justDone)
            .ThenBy(w => progress.Words[w.Text].LastShown)
            .FirstOrDefault();
    }

    /// <summary>Yarın sorulacak kelimeler.</summary>
    public static IEnumerable<Word> DueTomorrow(WordBook book, Progress progress, DateTimeOffset now, TimeZoneInfo zone)
    {
        var dayAfter = StartOfDay(now, 2, zone);
        return book.Words.Where(w => progress.Words.TryGetValue(w.Text, out var entry) && !entry.Finished && entry.Due < dayAfter);
    }

    public static WordProgress MarkShown(Progress progress, Word word, DateTimeOffset now)
    {
        if (!progress.Words.TryGetValue(word.Text, out var entry))
            progress.Words[word.Text] = entry = new WordProgress { Introduced = now, Due = now };
        entry.LastShown = now;
        return entry;
    }

    /// <summary>Biten alıştırmanın sonucunu işler.</summary>
    /// <param name="passed">İlk denemede doğru yanıt; tanıtım olan 1. adımda her zaman true.</param>
    public static void Apply(WordProgress entry, bool passed, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (passed)
        {
            entry.Finished = entry.Step == LastStep;
            entry.Learned |= entry.Step == 6;
            entry.Step = entry.Exam ? 6 : Math.Min(entry.Step + 1, LastStep);
            // Kelime ilk gün iki kez görülür; sonrasında beklemeler yerel takvim günüyle sayılır.
            entry.Due = entry.Step == 2 ? now.AddHours(1) : StartOfDay(now, DaysBefore(entry.Step), zone);
        }
        else
        {
            if (entry.Step >= 6)
            {
                entry.Step = 5;
                entry.Learned = false;
            }
            entry.Due = StartOfDay(now, 1, zone);
        }

        entry.Exam = false;
        entry.WrongTry = null;
        entry.AlsoForgiven = false;
        entry.Draft = null;
    }

    /// <summary>Seviye ölçümünde bilinen kelime: 14 gün sonra yazarak sınanır, o zamana dek öğrenilmiş sayılmaz.</summary>
    public static WordProgress KnownBefore(DateTimeOffset now, TimeZoneInfo zone) =>
        new() { Step = 6, LastShown = now, Due = StartOfDay(now, DaysBefore(6), zone) };

    /// <summary>
    /// Bilgisayarın saati ileri gitmiş ve sonradan düzeltilmişse kayıtlar gelecekte kalır; düzeltilmezse
    /// kelimeler o tarihe kadar gelmez. Aralıkları koruyarak bugüne çeker.
    /// </summary>
    public static void PullBackFromFuture(Progress progress, DateTimeOffset now)
    {
        if (progress.CurrentSince > now)
            progress.CurrentSince = now;

        foreach (var entry in progress.Words.Values)
        {
            if (entry.LastShown > now)
            {
                var ahead = entry.LastShown - now;
                entry.Introduced -= ahead;
                entry.LastShown = now;
                entry.Due -= ahead;
            }
            if (entry.Due > now.AddDays(LongestWaitDays))
                entry.Due = now.AddDays(LongestWaitDays);
        }
    }

    public static DateOnly LocalDay(DateTimeOffset time, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time, zone).DateTime);

    /// <summary>Önceki doğru yanıttan bu adıma kadar geçmesi gereken gün.</summary>
    private static int DaysBefore(int step) => step switch
    {
        3 => 1,
        4 => 3,
        5 => 7,
        6 => 14,
        _ => LongestWaitDays,
    };

    private static DateTimeOffset StartOfDay(DateTimeOffset now, int daysLater, TimeZoneInfo zone)
    {
        var midnight = LocalDay(now, zone).AddDays(daysLater).ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight)).ToUniversalTime();
    }

    private static bool HasRoomToday(Progress progress, DateOnly today, int extensions) =>
        // Eklenen her kelime ilk gün iki alıştırmadır: tahmin ve harflerinden kurma.
        progress.PracticedOn != today || progress.PracticedCount < ExercisesPerDay(progress.Settings) + 2 * extensions;

    private static bool IsEarly(Progress progress, string word) =>
        progress.Words.TryGetValue(word, out var entry) && entry.Step <= LastEarlyStep;
}
