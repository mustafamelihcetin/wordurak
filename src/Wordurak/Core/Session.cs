namespace Wordurak.Core;

/// <summary>Yanıttan sonra kartta ne görüneceği.</summary>
/// <param name="IsFinal">false ise soru açık kalır ve bir kez daha denenir.</param>
/// <param name="Pattern">Aranan kelimenin ilk harfi ve harf sayısı: "d _ _ _".</param>
/// <param name="IsRight">Yanıt doğru; ikinci denemede bulunmuş olsa da.</param>
/// <param name="WhatNext">Kelimenin ne zaman ve nasıl geri geleceği.</param>
/// <param name="Rest">Sırada başka soru yoksa dolu; varsa kullanıcı "Devam" diyebilir.</param>
public sealed record Outcome(
    bool IsFinal, string Message, IReadOnlyList<LetterMark> Marks, bool ShowNote, string WhatNext = "", Rest? Rest = null,
    string Pattern = "", bool IsRight = false);

/// <summary>Şeritte soru yokken söylenecekler.</summary>
/// <param name="CanContinue">Beklemeden yapılabilecek bir alıştırma var.</param>
/// <param name="CanExtend">"Bir kelime daha" denebilir.</param>
public sealed record Rest(string Message, string Tomorrow, bool CanContinue, bool CanExtend);

/// <summary>Şeritte duran kelimeyi yönetir: ne zaman değişir, yanıt ne yapar, ne zaman diske yazılır.</summary>
public sealed class Session
{
    private static readonly TimeSpan ShortestDisplay = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ShortestIdle = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan LongestIdle = TimeSpan.FromMinutes(5);

    private readonly WordBook _book;
    private readonly Progress _progress;
    private readonly Action<Progress> _save;
    private readonly TimeProvider _clock;
    private bool _unsaved;
    private (DateTimeOffset Clock, long Timestamp)? _lastLook;

    /// <param name="save">İlerlemeyi diske yazar; dönmeden yazmış olmalıdır.</param>
    public Session(WordBook book, Progress progress, Action<Progress> save, TimeProvider clock)
    {
        (_book, _progress, _save, _clock) = (book, progress, save, clock);

        if (book.Find(progress.CurrentWord) is { } word && progress.Words.TryGetValue(word.Text, out var entry) && !entry.Finished)
            Current = new Exercise(word, entry.Step, entry.Exam);
        else
            progress.CurrentWord = null;
    }

    /// <summary>
    /// Şeritte duran soru; sorulacak bir şey yoksa null. Yanıtlanınca sonuç kartı açık kaldığı sürece aynı
    /// kalır, kart kapanırken <see cref="MoveOn"/> değiştirir.
    /// </summary>
    public Exercise? Current { get; private set; }

    public bool AwaitsReply => _progress.CurrentWord is not null;

    /// <summary>Sonucu ekranda; sıradakine geçilmedi.</summary>
    public bool IsAnswered => Current is not null && !AwaitsReply;

    /// <summary>Kullanıcı programla ilk kez karşılaşıyor; daha hiçbir alıştırma bitmedi.</summary>
    private bool IsFirstEver => _progress.PracticedOn == default;

    /// <summary>Kart kapanıp yeniden açılınca kutuya geri konacak yarım yazı.</summary>
    public string Draft => Entry.Draft ?? "";

    /// <summary>İlk denemede yanlış yazılmış ve ikinci hak bekliyorsa ilk denemenin sonucu.</summary>
    public Outcome? PendingRetry => Entry.WrongTry is { } typed ? Retry(AnswerCheck.Run(_book, Current!, typed)) : null;

    public bool LevelAsked => _progress.LevelAsked;

    /// <summary>Atanınca diske yazılır.</summary>
    public Settings Settings
    {
        get => _progress.Settings;
        set
        {
            _progress.Settings = value;
            Save();
        }
    }

    public bool HiddenToday
    {
        get => _progress.HiddenOn == Today;
        set
        {
            _progress.HiddenOn = value ? Today : null;
            Save();
        }
    }

    /// <summary>
    /// Sorunun üstünde bir kez söylenecek tek cümle: ilk kartta yöntem, seviye bitince geçilen seviye.
    /// </summary>
    public string Notice =>
        IsFirstEver ? "Bu kelimeyi birkaç gün boyunca farklı yollardan soracağım."
        : LevelChangeKey() is { } change && change.Key != _progress.LevelChangeTold
            ? $"{change.Finished.Name()} bitti, {change.Next.Name()} kelimelerle sürüyoruz."
            : "";

    /// <summary>Son kayıt denemesi başarısız oldu; ilerleme şimdilik yalnız bellekte.</summary>
    public bool CannotSave => _unsaved;

    /// <summary>Şeritte nokta dururken üstüne gelene söylenecekler.</summary>
    public Rest Rest
    {
        get
        {
            var canContinue = NextInTour(Extensions) is not null;
            const int most = 4;
            var tomorrow = Scheduler.DueTomorrow(_book, _progress, _clock.GetUtcNow(), _clock.LocalTimeZone)
                .Select(w => w.Text).Take(most + 1).ToList();
            var names = string.Join(", ", tomorrow.Take(most)) + (tomorrow.Count > most ? "…" : ".");
            return new Rest(
                canContinue ? "Şimdilik bu kadar." : "Bugünlük bitti.",
                canContinue ? "" : $"{(HasNewWords ? "" : "Listede yeni kelime kalmadı. ")}{(tomorrow.Count == 0 ? "" : $"Yarın: {names}")}".Trim(),
                canContinue,
                CanExtend: !canContinue && Extensions < Scheduler.ExtensionsPerDay && NextInTour(Extensions + 1) is not null);
        }
    }

    private bool HasNewWords => _book.Words.Any(w => !_progress.Words.ContainsKey(w.Text));

    private int Extensions => Scheduler.Extensions(_progress, Today);

    private DateOnly Today => Scheduler.LocalDay(_clock.GetUtcNow(), _clock.LocalTimeZone);

    private WordProgress Entry => _progress.Words[_progress.CurrentWord!];

    /// <summary>
    /// Kullanıcı dokunmadan olan değişim: uygun andaysa sıradaki kelimeye geçer. Kullanıcı yazarken (boşta süresi kısa), başında değilken
    /// (boşta süresi uzun) ya da şeritle ilgilenirken hiçbir şey değişmez.
    /// </summary>
    /// <returns><see cref="Current"/> değiştiyse true.</returns>
    public bool Advance(TimeSpan idle, bool inUse)
    {
        if (inUse || idle < ShortestIdle || idle > LongestIdle)
            return false;

        var now = _clock.GetUtcNow();
        FollowClock(now);
        if (AwaitsReply && now - _progress.CurrentSince < ShortestDisplay)
            return false;

        var next = Scheduler.Next(_book, _progress, now, _clock.LocalTimeZone, Extensions);
        if (next is null)
            return false;
        Show(next);
        return true;
    }

    /// <summary>
    /// Kullanıcının dokunuşuna karşılık: hemen sıradakine geçer, sorulacak bir şey yoksa
    /// <see cref="Current"/> null olur. Yanıtlanmamış soru yerinde kalır.
    /// </summary>
    /// <param name="touring">"Devam" dendi: 2. adımın 1 saatlik beklemesi aranmaz.</param>
    public void MoveOn(bool touring = false)
    {
        if (AwaitsReply)
            return;
        var now = _clock.GetUtcNow();
        FollowClock(now);
        var next = touring
            ? NextInTour(Extensions)
            : Scheduler.Next(_book, _progress, now, _clock.LocalTimeZone, Extensions);
        if (next is null)
            Current = null;
        else
            Show(next);
    }

    /// <summary>"Bir kelime daha": bugünün sınırını bir kelimelik genişletir ve onu getirir.</summary>
    public void Extend()
    {
        if (!Rest.CanExtend)
            return;
        _progress.ExtendedCount = Extensions + 1;
        _progress.ExtendedOn = Today;
        MoveOn(touring: true);
    }

    /// <summary>Harfleri dizilen ya da yazılan yanıtı denetler.</summary>
    public Outcome Submit(string typed)
    {
        var exercise = Current!;
        var check = AnswerCheck.Run(_book, exercise, typed);
        switch (check.Verdict)
        {
            case Verdict.Right:
                var first = Entry.WrongTry is null;
                return Finish(first, $"{(first ? "Doğru." : "Oldu.")} {check.Message}".Trim(), showNote: exercise.Step == 5, isRight: true);

            case Verdict.Also when !Entry.AlsoForgiven:
                Entry.AlsoForgiven = true;
                Save();
                return Retry(check);

            case Verdict.Also or Verdict.Wrong when Entry.WrongTry is null:
                Entry.WrongTry = typed;
                Save();
                return Retry(check);

            default:
                return Finish(passed: false, $"Doğrusu “{exercise.Answer}”. {check.Reason}".Trim(), showNote: true);
        }
    }

    /// <summary>"Bilmiyorum" ya da ikinci yanlış: doğru yanıt gösterilir.</summary>
    public Outcome GiveUp()
    {
        return Finish(passed: false, $"Doğrusu “{Current!.Answer}”.", showNote: true);
    }

    /// <summary>
    /// 1. adımdaki tahmin. Ölçmez, tanıtır: doğru anlam her durumda gösterilir ve kelime 2. adıma geçer.
    /// </summary>
    /// <param name="option">Seçilen anlam; "Bilmiyorum, göster" için null.</param>
    public Outcome Guess(string? option)
    {
        var meaning = Current!.Word.Tr;
        var message = option is null ? "" : option == meaning ? "Doğru." : $"“{option}” değil, “{meaning}” demek.";
        return Finish(passed: true, message, showNote: true, isRight: option == meaning);
    }

    /// <summary>"Bunu biliyorum": söze inanmaz, 3. adımın sorusunu sorar.</summary>
    public void StartExam()
    {
        Entry.Exam = true;
        Current = Current! with { Exam = true };
        Save();
    }

    public void KeepDraft(string draft)
    {
        if (!AwaitsReply || draft == Draft)
            return;
        Entry.Draft = draft;
        Save();
    }

    public void MarkLevelAsked()
    {
        _progress.LevelAsked = true;
        Save();
    }

    /// <summary>Seviye ölçümünde doğru bilinen kelime. Yola girmiş kelimenin yeri değişmez.</summary>
    public void SkipAhead(Word word)
    {
        FollowClock(_clock.GetUtcNow());
        if (Scheduler.AddKnown(_progress, word, _clock.LocalTimeZone))
            Save();
    }

    /// <summary>
    /// "Kelimelerim" sekmesinin listeleri, alfabe sırasında. Seviye ölçümünde bilinip daha hiç sorulmamış
    /// kelimeler yoktur: kullanıcı onlarla burada karşılaşmadı.
    /// </summary>
    public ILookup<bool, Word> WordsByLearned()
    {
        // Saat az önce geri alındıysa listedeki günler ona göre yazılsın.
        FollowClock(_clock.GetUtcNow());
        return _book.Words
            .Where(w => _progress.Words.TryGetValue(w.Text, out var entry) && !entry.FromLevelTest)
            .OrderBy(w => w.Text, StringComparer.Ordinal)
            .ToLookup(w => _progress.Words[w.Text].Learned);
    }

    /// <summary>"Yazabiliyorsun. 4 gün sonra cümlede soracağım."</summary>
    public string StatusOf(Word word)
    {
        var entry = _progress.Words[word.Text];
        var passed = entry.LastPassed == 0 ? entry.Step - 1 : entry.LastPassed;
        var ability = entry.Learned || entry.Finished ? "Öğrendin." : passed switch
        {
            0 => "Yeni tanışıyorsun.",
            1 => "Tanıştın.",
            2 => "Harflerinden kurabiliyorsun.",
            3 => "Yazabiliyorsun.",
            4 => "Cümlede doğru yazabiliyorsun.",
            _ => new Exercise(word, 5).AsksPair ? "Eşiyle yazabiliyorsun." : "Cümlede doğru yazabiliyorsun.",
        };
        if (entry.Finished)
            return $"{ability} Artık sormayacağım.";

        var days = Scheduler.DueDay(entry, _clock.GetUtcNow(), _clock.LocalTimeZone).DayNumber - Today.DayNumber;
        var when = days switch { 0 => "Bugün", 1 => "Yarın", _ => $"{days} gün sonra" };
        var how = entry.Step switch
        {
            1 => "anlamını soracağım.",
            2 => "harflerinden kurduracağım.",
            3 or 6 => "yazmanı isteyeceğim.",
            7 => "son kez soracağım.",
            _ => "cümlede soracağım.",
        };
        return $"{ability} {when} {how}";
    }

    /// <summary>Önceki kayıt başarısız olduysa (disk dolu, dosya kilitli) yeniden dener.</summary>
    public void RetrySave()
    {
        if (_unsaved)
            Save();
    }

    private static Outcome Retry(AnswerCheck check) => new(false, check.Message, check.Marks, ShowNote: false, Pattern: check.Pattern);

    private Word? NextInTour(int extensions) => Scheduler.NextInTour(
        _book, _progress, _clock.GetUtcNow(), _clock.LocalTimeZone, extensions, justDone: Current?.Word);

    /// <summary>Şeritteki yeni kelime seçili seviyeden değilse ve öncekiler gerçekten bittiyse geçişin adı.</summary>
    private (string Key, Level Finished, Level Next)? LevelChangeKey()
    {
        if (Current is not { Step: 1 } current)
            return null;
        var next = current.Word.Level;
        var earlier = LevelCheck.LevelOrder(_progress.Settings.Level).TakeWhile(l => l != next).ToList();
        // Karışmasın diye bekletilen kelime varsa seviye bitmiş değildir.
        if (earlier.Count == 0 || earlier.Any(l => LevelCheck.WordsOf(_book.Words, l).Any(w => !_progress.Words.ContainsKey(w.Text))))
            return null;
        return ($"{_progress.Settings.Level}>{next}", earlier[^1], next);
    }

    private void Show(Word word)
    {
        var now = _clock.GetUtcNow();
        var entry = Scheduler.MarkShown(_progress, word, now);
        _progress.CurrentWord = word.Text;
        _progress.CurrentSince = now;
        Current = new Exercise(word, entry.Step, entry.Exam);
        Save();
    }

    private Outcome Finish(bool passed, string message, bool showNote, bool isRight = false)
    {
        _progress.LevelChangeTold = LevelChangeKey()?.Key ?? _progress.LevelChangeTold;
        var entry = Entry;
        FollowClock(_clock.GetUtcNow());
        Scheduler.Apply(entry, passed, _progress.SteadyTime, _clock.LocalTimeZone);
        FollowClock(_clock.GetUtcNow());
        _progress.CurrentWord = null;
        _progress.PracticedCount = _progress.PracticedOn == Today ? _progress.PracticedCount + 1 : 1;
        _progress.PracticedOn = Today;
        Save();

        var rest = Rest;
        return new(true, message, [], showNote, isRight && !passed ? "Pekişsin diye yarın bir kez daha sorarım." : WhatNext(entry), rest.CanContinue ? null : rest, IsRight: isRight);
    }

    private string WhatNext(WordProgress entry)
    {
        if (entry.Finished)
            return "Öğrendin. Bu kelimeyi artık sormayacağım.";
        if (entry.Step == 7)
            return "Öğrendin. Üç ay sonra son kez sorarım.";
        // 2. adıma yeni geçen kelimenin vakti saatle, harfleri yanlış dizilenin yarına verilir.
        if (Current!.Step == 1 && entry.Step == 2)
            return "Sırada harflerinden kurmak var.";
        if (Current.Step > 2 && entry.Step == 2)
            return "Yarın harflerinden kuracağız.";
        var days = Scheduler.LocalDay(entry.Due, _clock.LocalTimeZone).DayNumber
            - Scheduler.LocalDay(entry.WaitFrom, _clock.LocalTimeZone).DayNumber;
        return days == 1 ? "Yarın yeniden sorarım." : $"{days} gün sonra yeniden sorarım.";
    }

    private void FollowClock(DateTimeOffset now)
    {
        // Geçen süre sayacı, saat elle değiştirilince oynamaz.
        var jumped = _lastLook is { } last
            && ((now - last.Clock) - _clock.GetElapsedTime(last.Timestamp)).Duration() > TimeSpan.FromMinutes(1);
        _lastLook = (now, _clock.GetTimestamp());
        if (Scheduler.FollowClock(_progress, now, _clock.LocalTimeZone, jumped))
            Save();
    }

    private void Save()
    {
        try
        {
            _save(_progress);
            _unsaved = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _unsaved = true;
        }
    }
}
