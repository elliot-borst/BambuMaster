using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using BambuMaster.Core;
using BambuMaster.Core.Protocol;
using BambuMaster.Theme;

namespace BambuMaster.TrayPanel;

/// <summary>
/// The panel's header (MenuPanel.header): the printer's name (a menu of every printer when there are several), its
/// link dot and "model · Wi-Fi" line, or "All Printers" with the fleet summary; then the all-printers switch, refresh
/// and settings.
/// </summary>
internal sealed class HeaderSection : PanelSection, IDisposable
{
    private readonly Grid _root;
    private readonly TextBlock _allTitle;
    private readonly ChromeButton _picker;
    private readonly TextBlock _pickerName;
    private readonly TextBlock _plainTitle;
    private readonly TextBlock _summary;
    private readonly FrameworkElement _linkRow;
    private readonly Ellipse _linkDot;
    private readonly TextBlock _linkLine;
    private readonly ChromeToggle _allToggle;
    private readonly PanelButtons _actions;

    public HeaderSection(PanelContext ctx) : base(ctx)
    {
        _root = Ui.Columns("*", "Auto");
        _root.Margin = new Thickness(4, 2, 0, 0);

        _allTitle = Ui.Text(Loc.T("All Printers"), Ramp.Title, FontWeights.Bold);
        _plainTitle = Ui.Text("", Ramp.Title, FontWeights.Bold);
        _pickerName = Ui.Text("", Ramp.Title, FontWeights.Bold);
        var chevron = Icons.Glyph(Icons.ChevronDown, 10);
        chevron.Margin = new Thickness(6, 2, 0, 0);
        _picker = new ChromeButton
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { _pickerName, chevron } },
            Padding = new Thickness(6, 2, 6, 3), Margin = new Thickness(-6, -2, 0, -1), HorizontalAlignment = HorizontalAlignment.Left,
            Expanded = false,
        };
        Ui.Tip(_picker, Loc.T("Show another printer"));
        _picker.Click += (_, _) => ShowPrinterMenu();

        _summary = Ui.Text("", Ramp.Footnote, null, ThemeKeys.TextSecondary);
        _linkDot = new Ellipse { Width = 6, Height = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 5, 0) };
        _linkLine = Ui.Text("", Ramp.Footnote, null, ThemeKeys.TextSecondary);
        var linkGrid = Ui.Columns("Auto", "*");
        linkGrid.Children.Add(Ui.At(_linkDot, 0));
        linkGrid.Children.Add(Ui.At(_linkLine, 1));
        _linkRow = linkGrid;

        var titles = new Stack { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { _allTitle, _picker, _plainTitle, _summary, _linkRow } };
        _root.Children.Add(Ui.At(titles, 0));

        _allToggle = new ChromeToggle
        {
            Width = Metrics.HeaderButton, Height = Metrics.HeaderButton, Padding = new Thickness(0), Content = Icons.Glyph(Icons.AllPrinters, 13),
            CornerRadius = Metrics.Round, Look = PanelButtons.Circle,
        };
        AutomationProperties.SetName(_allToggle, Loc.T("All Printers"));
        _allToggle.Click += (_, _) => Ctx.SetShowsAll(_allToggle.IsChecked == true);

        _actions = new PanelButtons(ctx);
        var buttons = new Stack { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        buttons.Children.Add(_allToggle);
        buttons.Children.Add(_actions.Root);
        _root.Children.Add(Ui.At(buttons, 1));
    }

    public override FrameworkElement Root => _root;

    protected override void Fill()
    {
        var multiple = Store.HasMultiplePrinters;
        var all = Ctx.ShowsAll() && multiple;
        var configured = Store.IsConfigured;
        _allTitle.Visibility = Show(all);
        _summary.Visibility = Show(all);
        _picker.Visibility = Show(!all && multiple);
        _plainTitle.Visibility = Show(!all && !multiple);
        _linkRow.Visibility = Show(!all);
        if (all) _summary.Text = PanelText.FleetSummary(Store);
        _pickerName.Text = Store.PrinterName;
        AutomationProperties.SetName(_picker, Store.PrinterName);
        _plainTitle.Text = configured ? Store.PrinterName : "BambuMaster";
        _linkLine.Text = PanelText.LinkLine(Store);
        _linkDot.Fill = Store.Current?.Phase switch
        {
            PrinterConnection.Phase.Online => Palette.Brush(Palette.Accent),
            PrinterConnection.Phase.Connecting => Palette.Brush(Palette.Paused),
            PrinterConnection.Phase.Idle or null => Ctx.Brush(ThemeKeys.TextSecondary),
            _ => Palette.Brush(Palette.Failed),
        };

        _allToggle.Visibility = Show(multiple);
        _allToggle.IsChecked = all;
        Ui.Tip(_allToggle, all ? Loc.T("Show one printer") : Loc.T("Show all printers"));
        _actions.Fill();
    }

    private static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    private void ShowPrinterMenu()
    {
        var entries = Store.Sessions.Select(s => new MenuEntry(Loc.F("%@ — %@", s.Config.Name, s.ShortState), () => Store.Select(s.Id),
            Checked: s.Id == Store.Current?.Id)).ToList();
        entries.Add(MenuEntry.Separator);
        entries.Add(new MenuEntry(Loc.T("Add Printer…"), () => Ctx.Navigate(PanelDestination.AddPrinter, null)));
        MenuPopup.Show(_picker, Ctx.Theme, entries);
    }

    public void Dispose() => _actions.Dispose();
}
