using System.Windows;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>Kartın penceresi. Yazı kutusuna tıklanınca etkinleşir, yazma bitince odağı aldığı yere geri verir.</summary>
internal sealed class CardWindow : QuietWindow
{
    private nint _previous;

    public CardWindow(CardView view)
    {
        Title = "Wordurak";
        Content = view;
    }

    /// <summary>Yazarken başka pencereye geçildi.</summary>
    public event Action? Abandoned;

    /// <returns>Windows kartı öne aldıysa true.</returns>
    public bool BeginTyping()
    {
        if (MayActivate)
            return true;
        _previous = Native.GetForegroundWindow();
        AllowActivation(true);
        if (Activate())
            return true;
        AllowActivation(false);
        return false;
    }

    /// <summary>Kullanıcı bu arada başka pencereye geçtiyse onun seçimi korunur.</summary>
    public void EndTyping()
    {
        if (!MayActivate)
            return;
        AllowActivation(false);
        if (Native.GetForegroundWindow() == Handle)
            Native.SetForegroundWindow(_previous);
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (MayActivate)
            Abandoned?.Invoke();
    }
}
