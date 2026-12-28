namespace Wordurak.Win32;

/// <summary>Aynı veri klasörüne tek kopya yazar. Exe yeniden açılırsa çalışan kopyaya haber gider.</summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly EventWaitHandle _reopened;
    private readonly Mutex _mutex;
    private RegisteredWaitHandle? _wait;

    private SingleInstance(EventWaitHandle reopened, Mutex mutex) => (_reopened, _mutex) = (reopened, mutex);

    /// <returns>Başka kopya çalışıyorsa null; o kopya bu sırada uyarılmıştır.</returns>
    public static SingleInstance? Claim(string name)
    {
        // Olay kilitten önce kurulur: kilidi dolu bulan kopya, dinleyeni daha hazır olmasa da haber bırakabilir.
        var reopened = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-open");
        var mutex = new Mutex(initiallyOwned: false, name, out var isFirst);
        if (isFirst)
            return new SingleInstance(reopened, mutex);

        // Windows yalnız kullanıcının az önce açtığı programa pencere öne getirme hakkı verir; hak devredilir.
        Native.AllowSetForegroundWindow(Native.ASFW_ANY);
        reopened.Set();
        // Öteki kopya tam kapanıyorsa haberi duymaz; bu sürede kapanırsa yerine bu kopya geçer.
        for (var tries = 0; tries < 15; tries++)
        {
            mutex.Dispose();
            Thread.Sleep(100);
            mutex = new Mutex(initiallyOwned: false, name, out isFirst);
            if (isFirst)
                return new SingleInstance(reopened, mutex);
        }
        reopened.Dispose();
        mutex.Dispose();
        return null;
    }

    /// <param name="action">Havuz iş parçacığında çağrılır.</param>
    public void OnReopened(Action action) => _wait = ThreadPool.RegisterWaitForSingleObject(
        _reopened, (_, _) => action(), null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _wait?.Unregister(null);
        _reopened.Dispose();
        _mutex.Dispose();
    }
}
