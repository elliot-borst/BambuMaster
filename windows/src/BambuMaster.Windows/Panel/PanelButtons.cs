using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using BambuMaster.Core;
using BambuMaster.Theme;

namespace BambuMaster.TrayPanel;

/// <summary>Refresh, settings and hide: at the right of the header, or of the footer when the panel has no header.</summary>
internal sealed class PanelButtons : IDisposable
{
    private readonly PanelContext _ctx;
    private readonly ChromeButton _refresh;
    private readonly RotateTransform _spin = new();
    private readonly DispatcherTimer _spinLimit = new() { Interval = TimeSpan.FromSeconds(4) };
    private DateTimeOffset? _requestedAt;

    public PanelButtons(PanelContext ctx)
    {
        _ctx = ctx;
        var refreshGlyph = Icons.Glyph(Icons.Refresh, 13);
        refreshGlyph.RenderTransform = _spin;
        refreshGlyph.RenderTransformOrigin = new Point(0.5, 0.5);
        _refresh = HeaderButton(refreshGlyph, Loc.T("Refresh"), Loc.T("Ask the printer for a full status report"));
        _refresh.Click += (_, _) => StartRefresh();
        _spinLimit.Tick += (_, _) => FinishRefresh();
        var settings = HeaderButton(Icons.Glyph(Icons.Settings, 13), Loc.T("Settings"), Loc.T("Settings"));
        settings.Click += (_, _) => ctx.Navigate(PanelDestination.Settings, null);
        Root = new Stack { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _refresh, settings } };
        // Back to the tray, like Esc or a click outside: without it, people looking for a way to close the panel
        // reach for Quit.
        if (ctx.Hide is { } hide)
        {
            var hideButton = HeaderButton(Icons.Glyph("\uE921", 12), Loc.T("Hide"), $"{Loc.T("Hide")} (Esc)");
            hideButton.Click += (_, _) => hide();
            Root.Children.Add(hideButton);
        }
    }

    public Stack Root { get; }

    public static readonly ButtonLook Circle = new(ThemeKeys.ControlFill, ThemeKeys.ControlHover, ThemeKeys.SubtleHover);

    private static ChromeButton HeaderButton(UIElement glyph, string name, string help)
    {
        // The HeaderIconStyle: a circle of faint fill around the icon.
        var button = new ChromeButton
        {
            Width = Metrics.HeaderButton, Height = Metrics.HeaderButton, Padding = new Thickness(0), Content = glyph,
            CornerRadius = Metrics.Round, Look = Circle,
        };
        AutomationProperties.SetName(button, name);
        Ui.Tip(button, help);
        return button;
    }

    public void Fill()
    {
        _refresh.Visibility = _ctx.Store.IsConfigured ? Visibility.Visible : Visibility.Collapsed;
        // A reply after the request ends the spin.
        if (_requestedAt is { } asked && _ctx.Store.Current?.LastHeard is { } heard && heard >= asked) FinishRefresh();
    }

    /// <summary>Asks for a full report; the arrow turns until fresh data arrives, or for at most 4 s.</summary>
    private void StartRefresh()
    {
        if (_requestedAt is not null) return;
        _requestedAt = DateTimeOffset.Now;
        if (_ctx.Animate)
            _spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });
        _spinLimit.Start();
        _ctx.Store.Refresh();
    }

    private void FinishRefresh()
    {
        _requestedAt = null;
        _spinLimit.Stop();
        if (!_ctx.Animate)
        {
            // Animations turned off mid-turn: stop where it is.
            _spin.BeginAnimation(RotateTransform.AngleProperty, null);
            return;
        }
        // Finish the turn instead of snapping back.
        var angle = _spin.Angle % 360;
        _spin.BeginAnimation(RotateTransform.AngleProperty, angle < 1 ? null
            : new DoubleAnimation(angle, 360, TimeSpan.FromSeconds(0.9 * (360 - angle) / 360)) { FillBehavior = FillBehavior.Stop });
    }

    public void Dispose() => _spinLimit.Stop();
}
