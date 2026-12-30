using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using BambuMaster.Core;
using BambuMaster.Core.App;
using BambuMaster.Theme;

namespace BambuMaster.TrayPanel;

/// <summary>A short message after a command, sliding in above the footer. "Pausing…" is a toast: it leaves after
/// five seconds, but not while the pointer is on it (it has no action, so nothing in it takes the focus). An error ("The printer refused…") is a note in the
/// problem colour that stays until it's closed or the next command, read out at once (DesignMaster: never a toast
/// for an error).</summary>
internal sealed class ToastSection : PanelSection
{
    private readonly Border _root;
    private readonly AccessibleGroup _group;
    private readonly ContentControl _icon = new() { Focusable = false, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBlock _message = Ui.Paragraph("", Ramp.Body, ThemeKeys.TextPrimary, FontWeights.Medium);
    private readonly ChromeButton _close;
    private readonly TranslateTransform _slide = new();
    private Guid _shown;

    public ToastSection(PanelContext ctx) : base(ctx)
    {
        _close = new ChromeButton { Width = 24, Height = 24, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6, -3, -3, 0) };
        _close.Content = Icons.Glyph(Icons.Close, 10);
        var close = Loc.T("Close");
        AutomationProperties.SetName(_close, close);
        Ui.Tip(_close, close);
        _close.Click += (_, _) =>
        {
            // The note collapses under the focus: hand it on to the footer first.
            if (_close.IsKeyboardFocused) _close.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            Store.CloseToast();
        };
        var grid = Ui.Columns("Auto", "*", "Auto");
        grid.Children.Add(Ui.At(_icon, 0));
        grid.Children.Add(Ui.At(_message, 1));
        grid.Children.Add(Ui.At(_close, 2));
        _group = Ui.Group(grid, "");
        _root = new Border { Child = _group, CornerRadius = Metrics.Tile, Padding = new Thickness(10), BorderThickness = new Thickness(1), RenderTransform = _slide };
        Ui.Tint(_root, null);
        // Held while the pointer is on it; the store starts its time again once it leaves.
        _root.MouseEnter += (_, _) => Store.HoldToast(true);
        _root.MouseLeave += (_, _) => Store.HoldToast(false);
    }

    public override FrameworkElement Root => _root;

    protected override void Fill()
    {
        if (Store.Toast is not { } toast || toast.Id == _shown) return;
        _shown = toast.Id;
        var error = toast.IsError;
        Ui.Tint(_root, error ? Palette.Failed : null);
        _icon.Content = Icons.Glyph(error ? Icons.Alert : Icons.Done, 14, null, Ctx.Ink(error ? Palette.Failed : Palette.Accent));
        _message.Text = toast.Message;
        _close.Visibility = error ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(_group, toast.Message);
        // Errors are heard at once, toasts when the reader is idle.
        AutomationProperties.SetLiveSetting(_group, error ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
        Announce.Changed(_group);
        if (_root.IsMouseOver) Store.HoldToast(true);
        if (!Ctx.Animate) return;
        _root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Metrics.Fast));
        _slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, Metrics.Fast)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }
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
