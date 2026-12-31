using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using BambuMaster.Core;
using BambuMaster.Core.App;
using BambuMaster.AppWindow;
using BambuMaster.Theme;

namespace BambuMaster.TrayPanel;

/// <summary>
/// Core's stop confirmation: "Stop “Benchy”?", why it can't be undone, Stop Print or Keep Printing (DesignMaster's dialog).
/// Over the panel when the panel asked, which stays open meanwhile; inside the main window when that is where the person
/// is; otherwise (the tray menu) a window of its own.
/// </summary>
public sealed class StopConfirmer(Func<PanelWindow?> panel, Func<MainWindow?> window) : IConfirmer
{
    public bool ConfirmStop(string title, string detail)
    {
        var stop = Loc.T("Stop Print");
        var keep = Loc.T("Keep Printing");
        if (panel() is { IsVisible: true } owner)
        {
            using var hold = owner.HoldOpen();
            return Dialogs.Confirm(null, owner, title, detail, stop, keep);
        }
        var main = window() is { IsVisible: true, IsActive: true } w ? w : null;
        return Dialogs.Confirm(main?.View, main, title, detail, stop, keep);
    }
}
