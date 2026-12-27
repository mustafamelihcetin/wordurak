using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Wordurak.Core;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>
/// Köşede duran tek kelimelik şerit; sorulacak bir şey yokken yalnız küçük bir nokta. Sürüklenebilir,
/// başka hiçbir şeye tepki vermez.
/// </summary>
internal sealed class StripWindow : QuietWindow
{
    private const int DragThreshold = 4;

    private static readonly FontFamily English = new("Georgia");
    private static readonly FontFamily Turkish = new("Segoe UI");

    private readonly TextBlock _text = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse _dot = new() { Width = 8, Height = 8, StrokeThickness = 1 };
    private readonly Border _frame;
    private Palette _palette = Palette.Dark;
    private (int X, int Y)? _pressedAt;
    private PixelRect _boundsWhenPressed;

    public StripWindow()
    {
        Title = "Wordurak";
        _frame = new Border { Height = 32, Padding = new Thickness(12, 0, 12, 0), CornerRadius = new CornerRadius(6), Child = new Grid { Children = { _text, _dot } } };
        Content = _frame;
        MouseEnter += (_, _) => Recolor();
        MouseLeave += (_, _) => Recolor();
    }

    public event Action? DragStarted;
    public event Action? Dropped;

    public bool IsDragging { get; private set; }

    /// <param name="exercise">null ise nokta kalır.</param>
    public void Show(Exercise? exercise)
    {
        _text.Visibility = exercise is null ? Visibility.Collapsed : Visibility.Visible;
        _dot.Visibility = exercise is null ? Visibility.Visible : Visibility.Collapsed;
        Recolor();
        if (exercise is null)
            return;
        _text.Text = exercise.StripText;
        _text.FontFamily = exercise.StripIsTurkish ? Turkish : English;
        _text.FontSize = exercise.StripIsTurkish ? 15 : 17;
    }

    public void Apply(Palette palette)
    {
        _palette = palette;
        Recolor();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _pressedAt = Desktop.Cursor();
        _boundsWhenPressed = Bounds;
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressedAt is not { } start)
            return;

        var (x, y) = Desktop.Cursor();
        var (dx, dy) = (x - start.X, y - start.Y);
        if (!IsDragging)
        {
            if (Math.Abs(dx) < DragThreshold && Math.Abs(dy) < DragThreshold)
                return;
            IsDragging = true;
            DragStarted?.Invoke();
        }

        var from = _boundsWhenPressed;
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, from.Left + dx, from.Top + dy, from.Width, from.Height,
            Native.SWP_NOACTIVATE);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    // Sürükleme düğme bırakılmadan da bitebilir (şerit gizlenir, başka pencere fareyi alır).
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _pressedAt = null;
        if (!IsDragging)
            return;
        IsDragging = false;
        Dropped?.Invoke();
    }

    private void Recolor()
    {
        // Noktanın çevresi gözle görülmez ama tam saydam da değildir; tam saydam yer imleci arkaya geçirirdi.
        var surface = _dot.Visibility == Visibility.Visible ? 0.01 : IsMouseOver ? 1 : _palette.StripSurfaceOpacity;
        _frame.Background = Palette.Brush(_palette.Surface, surface);
        _dot.Fill = Palette.Brush(_palette.Text, IsMouseOver ? 1 : _palette.StripTextOpacity);
        // İnce karşıt çizgi: nokta her renkte duvar kâğıdında seçilir.
        _dot.Stroke = Palette.Brush(_palette.Surface, _palette.StripSurfaceOpacity);
        _text.Foreground = Palette.Brush(_palette.Text, IsMouseOver ? 1 : _palette.StripTextOpacity);
    }
}
