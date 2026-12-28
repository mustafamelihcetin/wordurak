using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Wordurak.Core;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>
/// Kendiliğinden ön pencere olmayan, görev çubuğunda ve Alt+Tab'da görünmeyen pencere.
/// Kullanıcının yazdığı yerden odağı almamak için gösterirken, taşırken ve tıklanınca etkinleşmez.
/// Tek istisna, kartta kullanıcının kendi tıkladığı yazı kutusudur.
/// </summary>
internal abstract class QuietWindow : Window
{
    private readonly Border _scaler = new();
    private double _textScale = 1;

    protected QuietWindow()
    {
        Content = _scaler;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
    }

    /// <summary>Alt+F4 ya da pencereyi kapatan başka program. Pencere bir kez yok olursa yeniden gösterilemez.</summary>
    public event Action? CloseAsked;

    protected UIElement View
    {
        set => _scaler.Child = value;
    }

    /// <summary>Windows'un metin boyutu ayarı. Yazıyla birlikte kutular da büyür, orantı korunur.</summary>
    public double TextScale
    {
        set
        {
            _textScale = value;
            _scaler.LayoutTransform = new ScaleTransform(value, value);
        }
    }

    public nint Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>Yalnız kullanıcı yazı kutusuna tıkladığında, yazma süresince true.</summary>
    protected bool MayActivate { get; private set; }

    public PixelRect Bounds => Desktop.Bounds(Handle);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        AllowActivation(false);
        HwndSource.FromHwnd(Handle).AddHook(RefuseActivation);
    }

    /// <summary>Programdan çıkarken WPF bu iptali dinlemez.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = true;
        CloseAsked?.Invoke();
    }

    /// <summary>İçeriği ölçer ve <paramref name="locate"/>'in söylediği yere koyar.</summary>
    /// <param name="locate">Genişlik ve yükseklikten (fiziksel piksel) hedef dikdörtgeni üretir.</param>
    public void Arrange(Screen screen, Func<int, int, PixelRect> locate)
    {
        var handle = Handle;
        Crisp.Apply(_scaler, screen.Scale * _textScale);
        // Farklı ölçekli ekrana geçerken WPF pencereyi kendisi yeniden boyutlandırır; ikinci tur bunu düzeltir.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            // Measure tek başına, içeride değişmiş ama sınırı aynı kalmış ögeleri eski boyuyla sayar.
            _scaler.UpdateLayout();
            _scaler.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var target = locate(
                (int)Math.Ceiling(_scaler.DesiredSize.Width * screen.Scale),
                (int)Math.Ceiling(_scaler.DesiredSize.Height * screen.Scale));
            if (Bounds == target)
                return;
            Native.SetWindowPos(handle, Native.HWND_TOPMOST, target.Left, target.Top, target.Width, target.Height,
                Native.SWP_NOACTIVATE);
        }
    }

    protected void AllowActivation(bool allow)
    {
        MayActivate = allow;
        var style = Native.GetWindowLong(Handle, Native.GWL_EXSTYLE) | Native.WS_EX_TOOLWINDOW;
        style = allow ? style & ~Native.WS_EX_NOACTIVATE : style | Native.WS_EX_NOACTIVATE;
        Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, style);
    }

    private nint RefuseActivation(nint window, int message, nint w, nint l, ref bool handled)
    {
        if (message != Native.WM_MOUSEACTIVATE || MayActivate)
            return 0;
        handled = true;
        return Native.MA_NOACTIVATE;
    }
}
