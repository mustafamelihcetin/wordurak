using System.Windows;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>Kartın penceresi. Yazı kutusuna tıklanınca ya da "Soruyu aç" denince etkinleşir, iş bitince odağı aldığı yere geri verir.</summary>
internal sealed class CardWindow : QuietWindow
{
    private nint _previous;

    public CardWindow(CardView view)
    {
        Title = "Wordurak";
        View = view;
    }

    /// <summary>Yazarken başka pencereye geçildi.</summary>
    public event Action? Abandoned;

    /// <param name="previous">Kart kapanınca odağın döneceği pencere.</param>
    /// <returns>Windows kartı öne aldıysa true.</returns>
    public bool BeginTyping(nint previous)
    {
        if (MayActivate)
            return true;
        _previous = previous;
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
