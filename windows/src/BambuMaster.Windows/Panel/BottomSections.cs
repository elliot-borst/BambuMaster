using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using BambuMaster.Core;
using BambuMaster.Core.App;
using BambuMaster.Theme;

namespace BambuMaster.TrayPanel;

/// <summary>A short message after a command ("Pausing…", "The printer refused…"), sliding in above the footer and
/// announced to screen readers.</summary>
internal sealed class ToastSection : PanelSection
{
    private readonly Toast _root;
    private readonly ContentControl _icon = new() { Focusable = false, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBlock _message = Ui.Paragraph("", Ramp.Body, ThemeKeys.TextPrimary, FontWeights.Medium);
    private readonly TranslateTransform _slide = new();
    private Guid _shown;

    public ToastSection(PanelContext ctx) : base(ctx)
    {
        var grid = Ui.Columns("Auto", "*");
        grid.Children.Add(Ui.At(_icon, 0));
        grid.Children.Add(Ui.At(_message, 1));
        _root = new Toast { Child = grid, CornerRadius = Metrics.Tile, Padding = new Thickness(10), BorderThickness = new Thickness(1), RenderTransform = _slide };
        Ui.Tint(_root, null);
        AutomationProperties.SetLiveSetting(_root, AutomationLiveSetting.Polite);
    }

    public override FrameworkElement Root => _root;

    protected override void Fill()
    {
        if (Store.Toast is not { } toast || toast.Id == _shown) return;
        _shown = toast.Id;
        _icon.Content = Icons.Glyph(toast.IsError ? Icons.Alert : Icons.Done, 14, null, Ctx.Ink(toast.IsError ? Palette.Paused : Palette.Accent));
        _message.Text = toast.Message;
        AutomationProperties.SetName(_root, toast.Message);
        Announce.Changed(_root);
        if (!Ctx.Animate) return;
        _root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Metrics.Fast));
        _slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, Metrics.Fast)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }

    private sealed class Toast : AccessibleCard;
}

/// <summary>Open BambuMaster (Ctrl+O) and Quit (Ctrl+Q); the window handles the shortcuts.</summary>
internal sealed class FooterSection : PanelSection, IDisposable
{
    private readonly Grid _root;
    private readonly Stack _tools;
    private readonly ChromeToggle _light;
    private readonly PanelButtons _actions;

    public FooterSection(PanelContext ctx) : base(ctx)
    {
        _light = new ChromeToggle
        {
            Width = Metrics.HeaderButton, Height = Metrics.HeaderButton, Padding = new Thickness(0), CornerRadius = Metrics.Round, Look = PanelButtons.Circle,
        };
        AutomationProperties.SetName(_light, Loc.T("Chamber light"));
        _light.Click += (_, _) => Store.ToggleLight();
        _actions = new PanelButtons(ctx);
        _tools = new Stack
        {
            Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0), Children = { _light, _actions.Root },
        };
        var icon = Icons.Glyph(Icons.OpenWindow, 13, ThemeKeys.TextPrimary);
        var label = Ui.Text(Loc.T("Open BambuMaster"), Ramp.Control, FontWeights.Medium);
        label.Margin = new Thickness(7, 0, 0, 1);
        var open = new ChromeButton { Padding = new Thickness(10, 6, 10, 6), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, label } } };
        AutomationProperties.SetName(open, Loc.T("Open BambuMaster"));
        AutomationProperties.SetAcceleratorKey(open, "Ctrl+O");
        open.Click += (_, _) => Ctx.Navigate(PanelDestination.Overview, null);
        var quit = new ChromeButton { Padding = new Thickness(10, 6, 10, 6), Content = Ui.Text(Loc.T("Quit"), Ramp.Control, FontWeights.Medium) };
        AutomationProperties.SetName(quit, Loc.T("Quit"));
        AutomationProperties.SetAcceleratorKey(quit, "Ctrl+Q");
        quit.Click += (_, _) => Ctx.Quit();
        _root = Ui.Columns("Auto", "*", "Auto");
        _root.Margin = new Thickness(-2, 0, -2, -2);
        _root.Children.Add(Ui.At(open, 0));
        _root.Children.Add(Ui.At(_tools, 1));
        _root.Children.Add(Ui.At(quit, 2));
    }

    public override FrameworkElement Root => _root;

    protected override void Fill()
    {
        var online = WidgetSection.Online(Store) && !(Ctx.ShowsAll() && Store.HasMultiplePrinters);
        var session = Store.Current;
        _light.Visibility = online && session!.Status!.ChamberLightOn is not null ? Visibility.Visible : Visibility.Collapsed;
        _actions.Root.Visibility = online && !Store.HasMultiplePrinters ? Visibility.Visible : Visibility.Collapsed;
        _actions.Fill();
        if (_light.Visibility != Visibility.Visible) return;
        var on = session!.ChamberLightOn;
        _light.Content = Icons.Draw(on ? Icons.Vector.BulbLit : Icons.Vector.Bulb, 13, on ? Palette.Brush(Palette.Lamp) : Ctx.Brush(ThemeKeys.TextPrimary));
        _light.IsChecked = on;
        Ui.Tip(_light, on ? Loc.T("Turn the chamber light off") : Loc.T("Turn the chamber light on"));
    }

    public void Dispose() => _actions.Dispose();
}
