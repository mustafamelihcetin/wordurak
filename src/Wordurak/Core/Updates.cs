namespace Wordurak.Core;

/// <summary>Yeni sürümün geldiği yer. Ağ yalnız <see cref="Find"/> ve <see cref="Download"/> içinde kullanılır.</summary>
public interface IUpdateFeed
{
    /// <summary>Kurulumla gelmeyen kopya (kaynaktan derlenen) kendini güncelleyemez.</summary>
    bool CanUpdate { get; }

    /// <summary>İndirilmiş, kurulmayı bekleyen sürüm; yoksa null.</summary>
    string? Downloaded { get; }

    /// <returns>Yeni sürüm; yoksa null.</returns>
    Task<string?> Find();

    /// <summary><see cref="Find"/> ile bulunanı indirir ve doğrular.</summary>
    Task Download();
}

public enum UpdateState
{
    NotChecked,
    Checking,
    Downloading,
    UpToDate,
    Ready,
    Failed,
}

/// <summary>Ne zaman denetleneceğine ve kurulacağına karar verir. Kullanıcıya hiçbir şey sormaz, haber çıkarmaz.</summary>
/// <param name="triedToInstall">
/// Program az önce güncelleme için yeniden açıldı. Sürüm hâlâ bekliyorsa kurulamamıştır; hemen yeniden
/// denemek programı aç-kapa döngüsüne sokardı.
/// </param>
public sealed class Updates(IUpdateFeed feed, Func<bool> isAutomatic, TimeProvider clock, bool triedToInstall = false)
{
    /// <summary>Bilgisayar açılırken ağla ve diskle yarışmasın.</summary>
    private static readonly TimeSpan FirstWait = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan BetweenChecks = TimeSpan.FromHours(24);
    private static readonly TimeSpan AfterFailure = TimeSpan.FromHours(4);

    /// <summary>Bu kadar dokunulmayan bilgisayarın başında kimse yok sayılır; yeniden başlayan şeridi gören olmaz.</summary>
    private static readonly TimeSpan Away = TimeSpan.FromMinutes(10);

    private long _since = clock.GetTimestamp();
    private TimeSpan _wait = triedToInstall && feed.Downloaded is not null ? AfterFailure : FirstWait;

    public event Action? Changed;

    public bool CanUpdate => feed.CanUpdate;
    public UpdateState State { get; private set; } = feed.Downloaded is null ? UpdateState.NotChecked
        : triedToInstall ? UpdateState.Failed
        : UpdateState.Ready;
    public string? Version { get; private set; } = feed.Downloaded;

    public bool IsBusy => State is UpdateState.Checking or UpdateState.Downloading;

    /// <summary>Saniyede bir çağrılır.</summary>
    public Task Tick() =>
        CanUpdate && isAutomatic() && !IsBusy && State != UpdateState.Ready && clock.GetElapsedTime(_since) >= _wait
            ? Check()
            : Task.CompletedTask;

    /// <summary>Program zaten açılıyor ya da kapanıyorken kurulabilir. Kapatana sormadan kurulmaz.</summary>
    public bool MayInstall => State == UpdateState.Ready && isAutomatic();

    /// <summary>Kendiliğinden kurmanın zamanı mı? Ekranda kart, pencere ya da oyun olmadığını çağıran bilir.</summary>
    public bool ShouldInstall(TimeSpan idle) => MayInstall && idle >= Away;

    /// <summary>"Denetle" düğmesi de bunu çağırır; o zaman kendiliğinden güncelleme kapalı olsa da bakılır.</summary>
    public async Task Check()
    {
        if (!CanUpdate || IsBusy || State == UpdateState.Ready)
            return;
        try
        {
            Set(UpdateState.Checking);
            Version = await feed.Find();
            if (Version is not null)
            {
                Set(UpdateState.Downloading);
                await feed.Download();
            }
            _wait = BetweenChecks;
            _since = clock.GetTimestamp();
            Set(Version is null ? UpdateState.UpToDate : UpdateState.Ready);
        }
        // Ağ, vekil sunucu, disk, yarım dosya: hata türü sayılamayacak kadar çok ve hiçbiri programı durdurmamalı.
        catch (Exception)
        {
            Version = null;
            _wait = AfterFailure;
            _since = clock.GetTimestamp();
            Set(UpdateState.Failed);
        }
    }

    /// <summary>Kurucu başlatılamadı; indirilen dosya durur, bir sonraki açılışta yeniden denenir.</summary>
    public void InstallFailed()
    {
        _wait = AfterFailure;
        _since = clock.GetTimestamp();
        Set(UpdateState.Failed);
    }

    private void Set(UpdateState state)
    {
        State = state;
        Changed?.Invoke();
    }
}
