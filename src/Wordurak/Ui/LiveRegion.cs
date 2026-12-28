using System.Windows;
using System.Windows.Automation.Peers;

namespace Wordurak.Ui;

/// <summary>
/// Ekran okuyucuya "bu yazı değişti" der. XAML'deki LiveSetting tek başına yetmez; olayı WPF kendisi göndermez.
/// </summary>
internal static class LiveRegion
{
    public static event Action<UIElement>? Announced;

    public static void Announce(UIElement element)
    {
        UIElementAutomationPeer.CreatePeerForElement(element)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        Announced?.Invoke(element);
    }
}
