using System.Windows.Forms;
using System.Windows.Forms.Integration;

namespace Wordurak.Ui;

/// <summary>Tepsi simgesi ve menüsü.</summary>
internal sealed class Tray : IDisposable
{
    private readonly NotifyIcon _icon;

    public Tray(Action openSettings, Action openQuestion, Func<bool> isHiddenToday, Action toggleHidden, Action exit)
    {
        // Menüde klavye çalışsın: WPF ileti döngüsü WinForms tuşlarını kendiliğinden iletmez.
        WindowsFormsHost.EnableWindowsFormsInterop();

        var hide = new ToolStripMenuItem("Bugün gizle", null, (_, _) => toggleHidden());
        var menu = new ContextMenuStrip();
        menu.Items.AddRange(
        [
            new ToolStripMenuItem("Soruyu aç", null, (_, _) => openQuestion()),
            new ToolStripMenuItem("Ayarlar", null, (_, _) => openSettings()),
            hide,
            new ToolStripMenuItem("Çıkış", null, (_, _) => exit()),
        ]);
        menu.Opening += (_, _) => hide.Text = isHiddenToday() ? "Göster" : "Bugün gizle";

        using var image = new MemoryStream(IconArt.Ico(SystemInformation.SmallIconSize.Width));
        _icon = new NotifyIcon
        {
            Icon = new System.Drawing.Icon(image),
            Text = "Wordurak",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                openSettings();
        };
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip!.Dispose();
        _icon.Dispose();
    }
}
