namespace Wordurak.Core;

/// <summary>Bir pencerenin tek andaki görüntüsü; Win32 katmanı doldurur.</summary>
public sealed record WindowSnapshot(
    nint Handle,
    int ProcessId,
    string ProcessName,
    PixelRect Bounds,
    PixelRect Screen,
    bool Visible = true,
    bool Minimized = false,
    bool Cloaked = false,
    bool Maximized = false,
    bool HasCaption = false,
    bool ToolWindow = false);

/// <summary>Oyun, film ya da sunum açıkken şeridin gizli kalmasına karar verir. Saniyede bir beslenir.</summary>
public sealed class FullscreenWatch(int ownProcessId, TimeProvider clock)
{
    private static readonly TimeSpan ClearBeforeShowing = TimeSpan.FromSeconds(3);

    // Süreç: Windows kapanan pencerenin numarasını başka programa verebilir.
    // Declared: kaplatılmış sıradan pencereye benziyor, tam ekran olduğunu Windows söyledi.
    private readonly Dictionary<nint, (int ProcessId, bool Declared)> _remembered = [];
    private long? _clearSince;

    /// <summary>Başlangıçta true: program oyun sırasında açılırsa şerit bir an bile görünmesin.</summary>
    public bool ShouldHide { get; private set; } = true;

    /// <param name="notificationState">SHQueryUserNotificationState sonucu.</param>
    /// <param name="foreground">Ön pencere; yoksa null.</param>
    /// <param name="read">Hatırlanan pencerenin güncel görüntüsü; kapanmışsa null.</param>
    public void Update(int notificationState, WindowSnapshot? foreground, Func<nint, WindowSnapshot?> read)
    {
        if (foreground is not null)
        {
            var declared = notificationState is 2 or 3 && LooksMaximized(foreground);
            // Öndeki pencere için Windows'un sözü günceldir: artık tam ekran demiyorsa unutulur.
            if (FillsScreen(foreground, declared))
                _remembered[foreground.Handle] = (foreground.ProcessId, declared);
            else
                _remembered.Remove(foreground.Handle);
        }

        // Oyun açıkken diğer ekrana tıklanınca ön pencere değişir ama oyun hâlâ ekrandadır.
        foreach (var (handle, (processId, declared)) in _remembered.ToList())
        {
            var window = read(handle);
            if (window is null || window.ProcessId != processId || !FillsScreen(window, declared))
                _remembered.Remove(handle);
        }

        if (IsBusy(notificationState) || _remembered.Count > 0)
        {
            _clearSince = null;
            ShouldHide = true;
            return;
        }

        _clearSince ??= clock.GetTimestamp();
        if (clock.GetElapsedTime(_clearSince.Value) >= ClearBeforeShowing)
            ShouldHide = false;
    }

    /// <summary>1 kilitli ya da ekran koruyucu, 2 meşgul, 3 tam ekran Direct3D, 4 sunum.</summary>
    private static bool IsBusy(int notificationState) => notificationState is >= 1 and <= 4;

    /// <summary>Görev çubuğu olmayan ekranda kaplatılmış sıradan pencere de bütün ekranı örter.</summary>
    private static bool LooksMaximized(WindowSnapshot w) => w.Maximized && w.HasCaption;

    private bool FillsScreen(WindowSnapshot w, bool declared) =>
        w is { Visible: true, Minimized: false, Cloaked: false, ToolWindow: false }
        && w.Bounds.Covers(w.Screen)
        && (declared || !LooksMaximized(w))
        && w.ProcessId != ownProcessId
        && !w.ProcessName.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase);
}
