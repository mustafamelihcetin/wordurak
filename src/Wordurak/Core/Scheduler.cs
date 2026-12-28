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

    private const int LongestWaitDays = 90;

    /// <summary>Aynı adımda art arda bu kadar başarısızlıkta kelime harf dizmeye iner.</summary>
    private const int FailuresBeforeHelp = 4;

    /// <summary>Seviye ölçümünden bir güne en çok bu kadar yoklama; yoksa hepsi iki hafta sonra aynı güne yığılırdı.</summary>
    private const int LevelTestChecksPerDay = 3;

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
            .Where(w => progress.Words.TryGetValue(w.Text, out var entry) && !entry.Finished && IsDue(entry, now, zone))
            .ToList();
        var others = waiting
            .Where(w => w.Text != progress.CurrentWord)
            .OrderBy(w => progress.Words[w.Text].LastShown)
            .ToList();

        var unseen = others.Find(w => IsUnseen(progress.Words[w.Text], now));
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
        // DueOn: harfleri bugün yanlış dizilen kelime yarını bekler; o bekleme kısaltılmaz.
        return book.Words
            .Where(w => progress.Words.TryGetValue(w.Text, out var entry) && entry.Step == 2 && entry.DueOn is null && !entry.Finished)
            .OrderBy(w => w == justDone)
            .ThenBy(w => progress.Words[w.Text].LastShown)
            .FirstOrDefault();
    }

    /// <summary>Yarın sorulacak kelimeler.</summary>
    public static IEnumerable<Word> DueTomorrow(WordBook book, Progress progress, DateTimeOffset now, TimeZoneInfo zone)
    {
        var dayAfter = StartOfDay(now, 2, zone);
        return book.Words.Where(w => progress.Words.TryGetValue(w.Text, out var entry) && !entry.Finished && DueTime(entry, now) < dayAfter);
    }

    public static WordProgress MarkShown(Progress progress, Word word, DateTimeOffset now)
    {
        if (!progress.Words.TryGetValue(word.Text, out var entry))
            progress.Words[word.Text] = entry = new WordProgress { Introduced = now, WaitFrom = now, Due = now };
        entry.LastShown = now;
        return entry;
    }

    /// <summary>Biten alıştırmanın sonucunu işler.</summary>
    /// <param name="passed">İlk denemede doğru yanıt; tanıtım olan 1. adımda her zaman true.</param>
    /// <param name="steadyNow"><see cref="Progress.SteadyTime"/>; saat gerideyken verilen yanıt, saat düzelince öne çekilmesin.</param>
    public static void Apply(WordProgress entry, bool passed, DateTimeOffset steadyNow, TimeZoneInfo zone)
    {
        entry.FromLevelTest = false;
        if (passed)
        {
            // Zaten bilinen kelime tanıtılmış sayılmaz, günün yeni kelime hakkından düşmez.
            if (entry.Exam)
                entry.Introduced = null;
            entry.LastPassed = entry.Exam ? 3 : entry.Step;
            entry.Failures = 0;
            entry.Finished = entry.Step == LastStep;
            entry.Learned |= entry.Step == 6;
            entry.Step = entry.Exam ? 6 : Math.Min(entry.Step + 1, LastStep);
            // Kelime ilk gün iki kez görülür; sonrasında beklemeler yerel takvim günüyle sayılır.
            Wait(entry, entry.Step == 2 ? null : DaysBefore(entry.Step), steadyNow, zone);
        }
        else
        {
            entry.Failures = entry.Exam ? 0 : entry.Failures + 1;
            if (entry.Step >= 6)
            {
                entry.Step = 5;
                entry.Learned = false;
                entry.Failures = 0;
            }
            else if (entry.Step > 2 && entry.Failures == FailuresBeforeHelp)
            {
                entry.Step = 2;
                entry.LastPassed = 1;
                entry.Failures = 0;
            }
            Wait(entry, 1, steadyNow, zone);
        }

        entry.Exam = false;
        entry.WrongTry = null;
        entry.AlsoForgiven = false;
        entry.Draft = null;
    }

    /// <summary>
    /// Seviye ölçümünde bilinen kelime: 14. günden başlayarak yer olan ilk günde yazarak sınanır, o zamana dek
    /// öğrenilmiş sayılmaz.
    /// </summary>
    /// <returns>Kelime zaten yoldaysa false; yeri değişmez.</returns>
    public static bool AddKnown(Progress progress, Word word, TimeZoneInfo zone)
    {
        if (progress.Words.ContainsKey(word.Text))
            return false;

        var today = LocalDay(progress.SteadyTime, zone);
        var days = DaysBefore(6);
        while (progress.Words.Values.Count(e => e.FromLevelTest && e.DueOn == today.AddDays(days)) >= LevelTestChecksPerDay)
            days++;

        var entry = new WordProgress { Step = 6, LastPassed = 1, FromLevelTest = true, LastShown = progress.SteadyTime };
        Wait(entry, days, progress.SteadyTime, zone);
        progress.Words[word.Text] = entry;
        return true;
    }

    /// <summary>Kelimenin sorulacağı ilk gün; vakti geçmişse bugün.</summary>
    public static DateOnly DueDay(WordProgress entry, DateTimeOffset now, TimeZoneInfo zone)
    {
        var day = LocalDay(DueTime(entry, now), zone);
        if (entry.WaitFrom <= now && entry.DueOn > day)
            day = entry.DueOn.Value;
        var today = LocalDay(now, zone);
        return day < today ? today : day;
    }

    /// <summary>
    /// Saat geri alınmışsa kayıtları ona göre hazırlar. Saatin geçici mi kaldığı yoksa eskiden mi yanlış
    /// olduğu bilinemez; bu yüzden <see cref="WordProgress.Due"/> hiç değiştirilmez, yanına saatin böyle
    /// kalması için ikinci bir vakit yazılır. O vakit beklemenin tamamını şimdiden sayar; saat
    /// yanlış kaldığı sürece geç getirebilir, erken getirmez.
    /// Bilinen sınır: bilgisayar uzun süre kapalı kalıp yanlış, eski bir tarihle açılırsa kapalı geçen süre
    /// hiçbir yerde görünmez. O sırada yanıtlanan kelimenin vakti son bilinen günden sayılır ve saat
    /// düzelince erken gelebilir.
    /// </summary>
    /// <param name="jumped">Saat, program açıkken geçen süreye uymayacak kadar oynadı.</param>
    /// <returns>Kaydedilmesi gereken bir şey değiştiyse true.</returns>
    public static bool FollowClock(Progress progress, DateTimeOffset now, TimeZoneInfo zone, bool jumped)
    {
        var before = progress.SteadyTime;
        if (now >= progress.SteadyTime)
            progress.SteadyTime = now;
        else if (now > progress.LastClock)
            progress.SteadyTime += now - progress.LastClock;
        progress.LastClock = now;

        if (progress.CurrentSince > now)
            progress.CurrentSince = now;

        // Gün değişince yazılır; yoksa kapanıp saati bozulan bilgisayar kaldığı günü bilmezdi.
        var changed = LocalDay(before, TimeZoneInfo.Utc) != LocalDay(progress.SteadyTime, TimeZoneInfo.Utc);
        foreach (var entry in progress.Words.Values)
        {
            // Bu alan eklenmeden önce yazılmış kayıt.
            if (entry.WaitFrom == default)
                entry.WaitFrom = entry.LastShown;

            var due = entry.DueIfClockStaysBehind;
            if (entry.WaitFrom <= now)
                due = null;
            else if (WholeWaitFrom(now, entry, zone) is var whole && (due is null || jumped || due > whole))
                due = whole;

            changed |= due != entry.DueIfClockStaysBehind;
            entry.DueIfClockStaysBehind = due;
        }
        return changed;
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

    /// <param name="days">null ise 1 saat.</param>
    private static void Wait(WordProgress entry, int? days, DateTimeOffset from, TimeZoneInfo zone)
    {
        entry.WaitFrom = from;
        entry.DueIfClockStaysBehind = null;
        entry.DueOn = days is { } count ? LocalDay(from, zone).AddDays(count) : null;
        entry.Due = days is null ? from.AddHours(1) : StartOfDay(from, days.Value, zone);
    }

    private static DateTimeOffset WholeWaitFrom(DateTimeOffset now, WordProgress entry, TimeZoneInfo zone)
    {
        var wait = entry.Due - entry.WaitFrom;
        var due = now + wait;
        if (entry.DueOn is null)
            return due;
        // Gece yarısına az kala başlamış "1 gün", bir saatten kısa olabilir; aynı gün iki kez sorulmasın.
        var startOfDay = StartOfDay(now, (int)Math.Ceiling(wait.TotalDays), zone);
        return due > startOfDay ? due : startOfDay;
    }

    private static DateTimeOffset DueTime(WordProgress entry, DateTimeOffset now) =>
        entry.WaitFrom > now ? entry.DueIfClockStaysBehind ?? DateTimeOffset.MaxValue : entry.Due;

    /// <summary>Vakti geldiğinden beri gösterilmedi; son gösterildiği an gelecekteyse saat o zamandan sonra geri alınmıştır.</summary>
    private static bool IsUnseen(WordProgress entry, DateTimeOffset now) =>
        entry.LastShown < DueTime(entry, now) || entry.LastShown > now;

    private static bool IsDue(WordProgress entry, DateTimeOffset now, TimeZoneInfo zone) =>
        DueTime(entry, now) <= now && (entry.WaitFrom > now || entry.DueOn is null || entry.DueOn <= LocalDay(now, zone));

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
