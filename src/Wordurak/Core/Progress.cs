namespace Wordurak.Core;

/// <summary>Diske yazılan her şey. Zamanlar UTC'dir; gün sınırı hesaplanırken yerel saate çevrilir.</summary>
public sealed class Progress
{
    public const int CurrentVersion = 2;

    /// <summary>Okunan dosyada yoksa 0 kalır; kayıt sırasında <see cref="CurrentVersion"/> yazılır.</summary>
    public int Version { get; set; }

    /// <summary>Yola girmiş kelimeler.</summary>
    public Dictionary<string, WordProgress> Words { get; init; } = [];

    /// <summary>Şeritte duran ve henüz sonuçlanmamış kelime. Sonuçlanınca boşalır.</summary>
    public string? CurrentWord { get; set; }
    public DateTimeOffset CurrentSince { get; set; }

    /// <summary>
    /// Saat geri alınmış olsa da geriye gitmeyen zaman. Olağan durumda şu andır; saat geri giderse kaldığı
    /// yerden ilerler, saat düzelince yeniden şu ana eşitlenir.
    /// </summary>
    public DateTimeOffset SteadyTime { get; set; }

    /// <summary>Saate en son bakıldığında gösterdiği.</summary>
    public DateTimeOffset LastClock { get; set; }

    /// <summary>Son alıştırma yapılan yerel gün ve o gün yapılan alıştırma sayısı.</summary>
    public DateOnly PracticedOn { get; set; }
    public int PracticedCount { get; set; }

    /// <summary>"Bir kelime daha" denen yerel gün ve o gün kaç kez dendiği.</summary>
    public DateOnly ExtendedOn { get; set; }
    public int ExtendedCount { get; set; }

    /// <summary>İlk açılıştaki "Nereden başlayalım?" sorusu gösterildi.</summary>
    public bool LevelAsked { get; set; }

    /// <summary>
    /// "İleri bitti, Orta kelimelerle sürüyoruz." denmiş geçiş: seçili seviye ve kelimenin seviyesi.
    /// </summary>
    public string? LevelChangeTold { get; set; }

    /// <summary>"Bugün gizle" denen yerel gün.</summary>
    public DateOnly? HiddenOn { get; set; }

    public Settings Settings { get; set; } = new();
}

public sealed class WordProgress
{
    /// <summary>1 Tahmin, 2 Kur, 3 Yaz, 4 Çekim, 5 Eş, 6 Yaz, 7 Yoklama.</summary>
    public int Step { get; set; } = 1;

    /// <summary>Tanıtıldığı an. Zaten bilindiği sınavla ya da seviye ölçümüyle görülen kelimede boştur.</summary>
    public DateTimeOffset? Introduced { get; set; }
    public DateTimeOffset LastShown { get; set; }
    public DateTimeOffset Due { get; set; }

    /// <summary>Şimdiki beklemenin başladığı an.</summary>
    public DateTimeOffset WaitFrom { get; set; }

    /// <summary>
    /// Gün olarak verilen beklemenin bittiği yerel gün. <see cref="Due"/> tek başına yetmez: batıya giden
    /// kullanıcıda o an, bir önceki güne düşer.
    /// </summary>
    public DateOnly? DueOn { get; set; }

    /// <summary>
    /// Yalnız saat beklemenin başından geriyse dolu: saat hiç düzelmezse kelimenin geleceği an.
    /// <see cref="Due"/> değişmez, saat düzelince o geçerlidir.
    /// </summary>
    public DateTimeOffset? DueIfClockStaysBehind { get; set; }

    public bool Learned { get; set; }

    /// <summary>Son yoklama da bilindi: bir daha gelmez.</summary>
    public bool Finished { get; set; }

    /// <summary>En son ilk denemede geçilen adım; 0 ise bu alan eklenmeden önceki kayıttır.</summary>
    public int LastPassed { get; set; }

    /// <summary>Şimdiki adımda art arda kaç kez ilk denemede yanlış yapıldığı.</summary>
    public int Failures { get; set; }

    /// <summary>Seviye ölçümünde bilindi, ilk yoklaması henüz yapılmadı.</summary>
    public bool FromLevelTest { get; set; }

    // Yarım kalan alıştırma. Diske yazılır; yoksa kartı ya da programı kapatmak ilk denemeyi geri verirdi.

    /// <summary>"Bunu biliyorum" sınavı sürüyor.</summary>
    public bool Exam { get; set; }

    /// <summary>İlk denemede yazılan yanlış yanıt.</summary>
    public string? WrongTry { get; set; }

    /// <summary>"Bu da olur" hakkı kullanıldı.</summary>
    public bool AlsoForgiven { get; set; }

    /// <summary>Kart kapanırken kutuda kalan yarım yazı.</summary>
    public string? Draft { get; set; }
}
