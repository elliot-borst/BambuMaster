using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using BambuMaster.Core;
using BambuMaster.Core.App;
using BambuMaster.Core.Model;
using BambuMaster.Core.Protocol;
using BambuMaster.CameraViews;
using BambuMaster.Theme;
using BambuMaster.TrayPanel;

namespace BambuMaster.AppWindow;

/// <summary>
/// One of the printer's issues: the message, its code with a copy button that ticks for
/// 1.5 s, the wiki link (resolved to the code's own page when clicked), Ignore (hides the code on this printer for
/// good, listed on the Printer page settings), and dismiss.
/// </summary>
internal sealed class IssueBanner : Border
{
    private static readonly HmsWiki Wiki = new();
    private readonly ChromeButton _copy;
    private readonly DispatcherTimer _copied = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private readonly PrinterIssue _issue;
    private readonly WindowContext _ctx;

    public IssueBanner(WindowContext ctx, PrinterIssue issue, Action? dismiss, Action? ignore = null)
    {
        _ctx = ctx;
        _issue = issue;
        var color = issue.Severity <= IssueSeverity.Fatal ? Palette.Failed : issue.Severity == IssueSeverity.Serious ? Palette.Paused : Palette.Preparing;
        var icon = Icons.Glyph(issue.Severity <= IssueSeverity.Serious ? Icons.Warning : Icons.Info, 16, null, ctx.Ink(color));
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 1, 12, 0);
        var message = Ui.Paragraph(issue.Message, WRamp.Detail, ThemeKeys.TextPrimary, FontWeights.SemiBold);
        var code = new TextBox
        {
            Text = issue.Id, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0),
            FontSize = 12, IsTabStop = false, VerticalAlignment = VerticalAlignment.Center,
        };
        code.SetResourceReference(Control.FontFamilyProperty, ThemeKeys.FontMono);
        code.SetResourceReference(Control.ForegroundProperty, ThemeKeys.TextSecondary);
        AutomationProperties.SetName(code, issue.Id);
        _copy = new ChromeButton { Width = 24, Height = 24, Padding = new Thickness(0), Margin = new Thickness(4, 0, 0, 0) };
        _copy.Click += (_, _) => Copy();
        _copied.Tick += (_, _) => ShowCopied(false);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { code, _copy } };
        if (issue.WikiUrl is { } url)
        {
            var wiki = W.Link(Loc.T("Wiki"), async () =>
            {
                Uri? page = null;
                try { page = await Wiki.ResolveAsync(url); }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { }
                W.Open(page ?? url);
            }, size: 12);
            wiki.Margin = new Thickness(6, 0, 0, 0);
            Ui.Tip(wiki, url.AbsoluteUri);
            row.Children.Add(wiki);
        }
        if (ignore is not null)
        {
            var link = W.Link(Loc.T("Ignore"), ignore, size: 12);
            link.Margin = new Thickness(10, 0, 0, 0);
            Ui.Tip(link, Loc.T("Never show this code for this printer. You can show it again in the printer's settings on the Printer page."));
            row.Children.Add(link);
        }
        var grid = Ui.Columns("Auto", "*", "Auto");
        grid.Children.Add(Ui.At(icon, 0));
        grid.Children.Add(Ui.At(new Stack { Spacing = 4, Children = { message, row } }, 1));
        if (dismiss is not null)
        {
            var close = new ChromeButton { Width = 28, Height = 28, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, -4, -4, 0), Content = Icons.Glyph(Icons.Close, 11) };
            AutomationProperties.SetName(close, Loc.T("Dismiss until the printer clears it"));
            Ui.Tip(close, Loc.T("Dismiss until the printer clears it"));
            close.Click += (_, _) => dismiss();
            grid.Children.Add(Ui.At(close, 2));
        }
        Child = grid;
        CornerRadius = Metrics.Card;
        Padding = new Thickness(14, 12, 14, 12);
        BorderThickness = new Thickness(1);
        Ui.Tint(this, color);
        // A group named by the message, its copy, wiki and dismiss buttons inside.
        AutomationProperties.SetName(this, issue.Message);
        ShowCopied(false);
        Unloaded += (_, _) => _copied.Stop();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new GroupPeer(this);

    private void Copy()
    {
        try { Clipboard.SetText(_issue.Id); }
        catch (ExternalException) { return; }
        ShowCopied(true);
        _copied.Stop();
        _copied.Start();
    }

    private void ShowCopied(bool copied)
    {
        if (!copied) _copied.Stop();
        _copy.Content = Icons.Glyph(copied ? Icons.Check : Icons.Copy, 11, copied ? null : ThemeKeys.TextSecondary, copied ? _ctx.Ink(Palette.Accent) : null);
        var label = copied ? Loc.T("Copied") : Loc.T("Copy code");
        AutomationProperties.SetName(_copy, label);
        Ui.Tip(_copy, label);
    }
}

/// <summary>
/// "Updated 3s ago" and a refresh button: asks the printer for a full report; the arrow
/// turns until fresh data arrives, or for at most 4 s, and the label says how recent the data is.
/// </summary>
internal sealed class RefreshControl : StackPanel, IDisposable
{
    private readonly WindowContext _ctx;
    private readonly TextBlock _label = Ui.Tabular(Ui.Text("", WRamp.Note, null, ThemeKeys.TextSecondary));
    private readonly RotateTransform _spin = new();
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _limit = new() { Interval = TimeSpan.FromSeconds(4) };
    private readonly ChromeButton _button;
    private DateTimeOffset? _requestedAt;

    public RefreshControl(WindowContext ctx)
    {
        _ctx = ctx;
        Orientation = Orientation.Horizontal;
        _label.Margin = new Thickness(0, 0, 10, 0);
        var glyph = Icons.Glyph(Icons.Refresh, 14);
        glyph.RenderTransform = _spin;
        glyph.RenderTransformOrigin = new Point(0.5, 0.5);
        _button = new ChromeButton { Width = 32, Height = 32, Padding = new Thickness(0), Content = glyph, Look = ButtonLook.Standard, CornerRadius = Metrics.Round };
        AutomationProperties.SetName(_button, Loc.T("Refresh"));
        AutomationProperties.SetAcceleratorKey(_button, "Ctrl+R");
        Ui.Tip(_button, Loc.T("Ask the printer for a full status report"));
        _button.Click += (_, _) => Start();
        Children.Add(_label);
        Children.Add(_button);
        _tick.Tick += (_, _) => Update();
        _limit.Tick += (_, _) => Finish();
        Loaded += (_, _) => _tick.Start();
        Unloaded += (_, _) => Dispose();
        Update();
    }

    public void Update()
    {
        var store = _ctx.Store;
        _button.IsEnabled = store.IsConfigured;
        if (_requestedAt is { } asked && store.Current?.LastHeard is { } heard && heard >= asked) Finish();
        _label.Text = Label();
    }

    private string Label()
    {
        var store = _ctx.Store;
        if (_requestedAt is not null) return Loc.T("Refreshing…");
        if (store.Current is not { LastHeard: { } heard, IsOnline: true }) return store.LinkSummary;
        var seconds = (int)(DateTimeOffset.Now - heard).TotalSeconds;
        if (seconds < 3) return Loc.T("Updated just now");
        if (seconds < 60) return Loc.F("Updated %llds ago", seconds);
        return Loc.F("Updated %@", PanelText.Ago(heard));
    }

    private void Start()
    {
        if (_requestedAt is not null) return;
        _requestedAt = DateTimeOffset.Now;
        if (_ctx.Animate)
            _spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });
        _limit.Start();
        _ctx.Store.Refresh();
        _label.Text = Label();
    }

    private void Finish()
    {
        _requestedAt = null;
        _limit.Stop();
        _spin.BeginAnimation(RotateTransform.AngleProperty, null);
        _label.Text = Label();
    }

    public void Dispose()
    {
        _tick.Stop();
        _limit.Stop();
    }
}

/// <summary>The printer's state as a small coloured label.</summary>
internal static class StateChip
{
    public static Border For(WindowContext ctx, PrinterSession session)
    {
        var online = session.IsOnline && session.Status is not null;
        var connecting = session.Phase is PrinterConnection.Phase.Connecting;
        var color = online ? Palette.For(session.Status!) : connecting ? Palette.Paused : Palette.Idle;
        var text = Ui.Text(PanelText.ChipText(session), 12, FontWeights.SemiBold);
        text.Foreground = online || connecting ? ctx.Ink(color) : ctx.Brush(ThemeKeys.TextSecondary);
        var chip = new Border
        {
            Child = text, CornerRadius = Metrics.Pill, Padding = new Thickness(8, 1, 8, 2), VerticalAlignment = VerticalAlignment.Center,
        };
        Ui.Capsule(chip);
        Ui.TintCapsule(chip, color, ctx.Dark);
        return chip;
    }
}

/// <summary>The camera on the Printer page: the picture as large as the card allows, with the stream's details, the pop-out
/// button (Ctrl+K) and Hide/Show in its heading. With the camera off, the way to turn it on.</summary>
internal static class CameraCard
{
    public static FrameworkElement Build(WindowContext ctx, PrinterSession session, Action changed)
    {
        if (!session.ShowsCamera) return Off(ctx, session);
        var shown = ctx.Settings.Get(WindowSettings.CameraOnPrinterPage, true);
        var feed = session.Camera;
        var detail = Ui.Text("", WRamp.Note, null, ThemeKeys.TextTertiary);
        var popOut = new ChromeButton { Width = 28, Height = 28, Padding = new Thickness(0), Content = Icons.Glyph(Icons.OpenWindow, 12) };
        AutomationProperties.SetName(popOut, Loc.T("Open the camera in its own window"));
        AutomationProperties.SetAcceleratorKey(popOut, "Ctrl+K");
        Ui.Tip(popOut, Loc.T("Open the camera in its own window"));
        popOut.Click += (_, _) => CameraWindow.Show(session);
        var toggle = W.Link(shown ? Loc.T("Hide") : Loc.T("Show"), () =>
        {
            ctx.Settings.Set(WindowSettings.CameraOnPrinterPage, !shown);
            changed();
        }, size: WRamp.Note);
        var actions = new Stack { Orientation = Orientation.Horizontal, Spacing = 6, Children = { detail, popOut, toggle } };
        AspectBox? box = null;
        var room = new Remainder { MinHeight = shown ? 280 : 0 };
        if (shown)
        {
            box = new AspectBox
            {
                Ratio = feed.AspectRatio, Child = new CameraPlayer(compact: false, cornerRadius: Metrics.Tile.TopLeft) { Session = session },
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            room.Child = box;
        }
        var card = W.Group(Loc.T("Camera"), Icons.Camera, room, trailing: actions);
        void Update()
        {
            detail.Text = shown ? feed.Detail ?? "" : "";
            if (box is not null) box.Ratio = feed.AspectRatio;
        }
        void OnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Update();
        card.Loaded += (_, _) => { feed.PropertyChanged += OnChanged; Update(); };
        card.Unloaded += (_, _) => feed.PropertyChanged -= OnChanged;
        Update();
        return card;
    }

    private static AccessibleGroup Off(WindowContext ctx, PrinterSession session)
    {
        var everywhere = !ctx.Store.CameraEnabled;
        var note = W.Note(everywhere ? Loc.T("The camera is off for every printer in Settings.") : Loc.T("Shows the printer's live view."), size: WRamp.Detail);
        note.TextAlignment = TextAlignment.Center;
        var show = everywhere
            ? W.Button(Loc.T("Open Settings"), () => ctx.Show(AppPage.Settings))
            : W.Button(Loc.T("Show"), () => ctx.Store.SetCameraEnabled(true, session.Id), accent: true);
        show.HorizontalAlignment = HorizontalAlignment.Center;
        return W.Group(Loc.T("Camera"), Icons.Camera, new Stack { Spacing = 14, VerticalAlignment = VerticalAlignment.Center, Children = { note, show } });
    }
}

/// <summary>The fans beside the temperatures: each fan's name, a hairline bar and its speed.</summary>
internal static class FanTile
{
    public static string Key(PrinterStatus s) => string.Join("#", FanSection.Readings(s).Select(f => $"{f.Title}{f.Value}")) + (s.PartFan > 0);

    public static FrameworkElement Build(WindowContext ctx, PrinterStatus s)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(Icons.Draw(Icons.Vector.Fan, 12, (s.PartFan ?? 0) > 0 ? Palette.Brush(Palette.Chamber) : ctx.Brush(ThemeKeys.TextSecondary)));
        var title = Ui.Text(Loc.T("Fans"), Ramp.Footnote, FontWeights.Medium, ThemeKeys.TextSecondary);
        title.Margin = new Thickness(5, 0, 0, 0);
        header.Children.Add(title);
        var rows = new Stack { Spacing = 8, Children = { header } };
        foreach (var (name, value) in FanSection.Readings(s))
        {
            var row = Ui.Columns("52", "*", "40");
            row.Children.Add(Ui.At(Ui.Text(name, Ramp.Caption, null, ThemeKeys.TextSecondary), 0));
            var bar = new ProgressCapsule(4) { Tint = Palette.WithAlpha(Palette.Chamber, 0.85), VerticalAlignment = VerticalAlignment.Center };
            bar.SetProgress((value ?? 0) / 100.0, false);
            row.Children.Add(Ui.At(bar, 1));
            var percent = Ui.Tabular(Ui.Text(value is { } v ? $"{v}%" : "–", Ramp.Caption, FontWeights.Medium));
            percent.HorizontalAlignment = HorizontalAlignment.Right;
            row.Children.Add(Ui.At(percent, 2));
            var item = new AccessibleStack { Children = { row } };
            AutomationProperties.SetName(item, $"{name}, {(value is { } p ? $"{p}%" : "–")}");
            rows.Children.Add(item);
        }
        var card = Ui.Card(rows, Metrics.Tile, new Thickness(11));
        card.MinWidth = 210;
        return card;
    }
}
