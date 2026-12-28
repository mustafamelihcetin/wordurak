using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Wordurak.Core;

namespace Wordurak.Win32;

/// <summary>Masaüstünün o anki hâlini okur. Karar vermez; kararlar Core'dadır.</summary>
internal static class Desktop
{
    /// <summary>Durum okunamazsa "bildirim kabul ediyor" (5) sayılır; gizlenme ön pencereye kalır.</summary>
    public static int NotificationState() =>
        Native.SHQueryUserNotificationState(out var state) == 0 ? state : 5;

    /// <summary>Son klavye ya da fare hareketinden beri geçen süre. Neyin yazıldığı okunmaz.</summary>
    public static TimeSpan IdleTime()
    {
        var info = new Native.LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<Native.LASTINPUTINFO>() };
        if (!Native.GetLastInputInfo(ref info))
            return TimeSpan.Zero;
        // İki sayaç da 49 günde bir başa döner; işaretsiz çıkarma bunu doğru hesaplar.
        return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.dwTime));
    }

    /// <summary>Ayarlar, Erişilebilirlik, Metin boyutu: 1 ile 2,25 arası.</summary>
    public static double TextScale()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
        return key?.GetValue("TextScaleFactor") is int percent ? Math.Clamp(percent / 100.0, 1, 2.25) : 1;
    }

    public static bool CursorIsIn(PixelRect rect) =>
        Native.GetCursorPos(out var point) && rect.Contains(point.X, point.Y);

    public static (int X, int Y) Cursor()
    {
        Native.GetCursorPos(out var point);
        return (point.X, point.Y);
    }

    public static IReadOnlyList<Screen> Screens()
    {
        var screens = new List<Screen>();
        Native.EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            if (Info(monitor) is { } info)
            {
                var scale = Native.GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
                screens.Add(new Screen(info.szDevice, Convert(info.rcMonitor), Convert(info.rcWork), scale,
                    (info.dwFlags & Native.MONITORINFOF_PRIMARY) != 0));
            }
            return true;
        }, 0);
        return screens;
    }

    public static WindowSnapshot? ForegroundWindow() => ReadWindow(Native.GetForegroundWindow());

    public static WindowSnapshot? ReadWindow(nint window)
    {
        if (!Native.IsWindow(window) || !Native.GetWindowRect(window, out var bounds))
            return null;
        if (Info(Native.MonitorFromWindow(window, Native.MONITOR_DEFAULTTONEAREST)) is not { } monitor)
            return null;

        Native.GetWindowThreadProcessId(window, out var processId);
        var cloaked = Native.DwmGetWindowAttribute(window, Native.DWMWA_CLOAKED, out var value, sizeof(int)) == 0
            && value != 0;
        var style = Native.GetWindowLong(window, Native.GWL_STYLE);
        var extended = Native.GetWindowLong(window, Native.GWL_EXSTYLE);

        return new WindowSnapshot(
            window,
            processId,
            ProcessName(processId),
            Convert(bounds),
            Convert(monitor.rcMonitor),
            Visible: Native.IsWindowVisible(window),
            Minimized: Native.IsIconic(window),
            Cloaked: cloaked,
            Maximized: Native.IsZoomed(window),
            HasCaption: (style & Native.WS_CAPTION) == Native.WS_CAPTION,
            ToolWindow: (extended & Native.WS_EX_TOOLWINDOW) != 0);
    }

    /// <summary>
    /// Masaüstünde yüzen küçük pencereler: her zaman üstte duranlar ve görev çubuğunda yeri olmayan araç
    /// pencereleri (dock, gösterge). Explorer'ınkiler geçicidir (tepsi açılırı, bildirim) ya da çalışma
    /// alanının dışındadır; sayılmaz.
    /// </summary>
    public static IReadOnlyList<PixelRect> FloatingWindows()
    {
        var handles = new List<nint>();
        Native.EnumWindows((window, _) =>
        {
            const int floating = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW;
            if (Native.IsWindowVisible(window) && (Native.GetWindowLong(window, Native.GWL_EXSTYLE) & floating) != 0)
                handles.Add(window);
            return true;
        }, 0);

        return [.. handles.Select(ReadWindow).OfType<WindowSnapshot>()
            .Where(w => !w.Cloaked && !w.Minimized && w.ProcessId != Environment.ProcessId
                && !w.ProcessName.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase))
            .Select(w => w.Bounds)];
    }

    public static PixelRect Bounds(nint window)
    {
        Native.GetWindowRect(window, out var rect);
        return Convert(rect);
    }

    /// <summary>Ad okunamazsa boş döner: korumalı bir oyun olabilir, gizlenmesi güvenli taraftır.</summary>
    private static string ProcessName(int processId)
    {
        var process = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process == 0)
            return "";
        try
        {
            var path = new StringBuilder(1024);
            var size = path.Capacity;
            return Native.QueryFullProcessImageName(process, 0, path, ref size) ? Path.GetFileName(path.ToString()) : "";
        }
        finally
        {
            Native.CloseHandle(process);
        }
    }

    private static Native.MONITORINFOEX? Info(nint monitor)
    {
        var info = new Native.MONITORINFOEX { cbSize = Marshal.SizeOf<Native.MONITORINFOEX>() };
        return Native.GetMonitorInfo(monitor, ref info) ? info : null;
    }

    private static PixelRect Convert(Native.RECT r) => new(r.Left, r.Top, r.Right, r.Bottom);
}
