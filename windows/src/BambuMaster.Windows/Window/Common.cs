using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BambuMaster.Core;
using BambuMaster.Core.App;
using BambuMaster.Core.Protocol;
using BambuMaster.Theme;
using BambuMaster.TrayPanel;

namespace BambuMaster.AppWindow;

/// <summary>The window's pages; <see cref="AppPages.Order"/> is the menu's order.</summary>
public enum AppPage { Fleet, Printer, Filament, Tray, Notifications, Widgets, Settings, Activity }

public static class AppPages
{
    public static readonly AppPage[] Order =
        [AppPage.Fleet, AppPage.Printer, AppPage.Filament, AppPage.Activity, AppPage.Widgets, AppPage.Tray, AppPage.Notifications, AppPage.Settings];

    public static string Title(this AppPage page) => page switch
    {
        AppPage.Fleet => Loc.T("All Printers"),
        AppPage.Printer => Loc.T("Printer"),
        AppPage.Filament => Loc.T("Filament"),
        AppPage.Tray => Loc.T("Tray", "Sidebar page: the tray icon and its panel"),
        AppPage.Notifications => Loc.T("Notifications"),
        AppPage.Widgets => Loc.T("Widgets"),
        AppPage.Settings => Loc.T("Settings"),
        _ => Loc.T("Activity"),
    };

    /// <summary>Ctrl + this digit opens the page; the same digits as the ⌘ shortcuts, which stay stable as pages
    /// are added.</summary>
    public static char Shortcut(this AppPage page) => page switch
    {
        AppPage.Fleet => '0',
        AppPage.Printer => '1',
        AppPage.Filament => '2',
        AppPage.Widgets => '3',
        AppPage.Settings => '4',
        AppPage.Tray => '7',
        AppPage.Notifications => '8',
        _ => '9',
    };

    /// <summary>The page's icon (Segoe Fluent Icons).</summary>
    public static string Glyph(this AppPage page) => page switch
    {
        AppPage.Fleet => "",          // ViewAll (square.grid.2x2)
        AppPage.Printer => "",        // Print (printer.fill)
        AppPage.Filament => "",       // CircleRing (circle.circle)
        AppPage.Tray => "",           // TVMonitor: the screen with its taskbar (menubar.rectangle)
        AppPage.Notifications => "",  // Ringer (bell.badge)
        AppPage.Widgets => "",        // Tiles (widget.medium)
        AppPage.Settings => "",       // Setting (gearshape)
        _ => "",       // Diagnostic (waveform.path.ecg)
    };
}

/// <summary>What the app hands the window beyond the store: the few things only the app can do.</summary>
public sealed class WindowServices
{
    /// <summary>Quits and starts again (a new language).</summary>
    public Action? Restart { get; init; }

    /// <summary>The updater (Settings → Updates); null in demo, developer and snapshot runs.</summary>
    public Platform.AppUpdater? Updates { get; init; }

    /// <summary>A tray setting changed (the percentage in the icon): the tray icon redraws.</summary>
    public Action? TrayChanged { get; init; }

    /// <summary>Snapshot runs: nothing reads the registry or opens anything.</summary>
    public bool Offscreen { get; init; }

    /// <summary>The desktop widgets (Rainmeter); null in demo, developer and snapshot runs, which must not touch them.</summary>
    public Widgets.WidgetHost? Widgets { get; init; }

    /// <summary>Whether Windows lets BambuMaster's toasts through (the Notifications page's banner); null when unknown.</summary>
    public Func<bool?>? ToastsEnabled { get; init; }
    /// <summary>Posts a sample notification (the Notifications page's test button).</summary>
    public Action? TestNotification { get; init; }
}

/// <summary>Keys this app adds to the settings (same file, Windows-only).</summary>
public static class WindowSettings
{
    /// <summary>The window's last frame, restored on the next open.</summary>
    public const string Frame = "windowFrame";
    /// <summary>The tray icon shows the percentage in place of the printer while printing.</summary>
    public const string TrayShowsPercent = "trayShowsPercent";
    /// <summary>The language picked in Settings (a catalog code); missing follows Windows.</summary>
    public const string Language = "appLanguage";
    /// <summary>The camera card on the Printer page is open.</summary>
    public const string CameraOnPrinterPage = "cameraOnPrinterPage";
}

/// <summary>What every page shares: the store, settings, theme, and the way to other pages.</summary>
internal sealed class WindowContext
{
    public required PrinterStore Store { get; init; }
    public required AppSettings Settings { get; init; }
    public required WindowServices Services { get; init; }
    public required ResourceDictionary Theme { get; init; }
    public required bool Dark { get; init; }
    /// <summary>Motion is on: asked for, and Windows' "Show animations" is on now (see PanelContext.Animate).</summary>
    public required bool Animate { get => field && AppTheme.AnimationsEnabled; init; }
    public required Action<AppPage> Show { get; init; }
    /// <summary>Opens setup for another printer.</summary>
    public required Action<DiscoveredPrinter?> AddPrinter { get; init; }
    /// <summary>The panel's context, so the window can host the panel's sections (job card, tiles, filament).</summary>
    public required PanelContext Panel { get; init; }

    public Brush Brush(string key) => (Brush?)Theme[key] ?? Brushes.Gray;
    public SolidColorBrush Ink(Color color) => Palette.Brush(Palette.Ink(color, Dark));
}

/// <summary>
/// A page of the window. <see cref="Build"/> makes its elements once; <see cref="Refresh"/> runs after every change
/// of the store (at most once per dispatcher turn) and updates them in place, or rebuilds the parts whose
/// <see cref="Region"/> key changed, so typing, focus and hover survive the printer's report every second.
/// </summary>
internal abstract class Page(WindowContext ctx) : IDisposable
{
    protected WindowContext Ctx { get; } = ctx;
    protected PrinterStore Store => Ctx.Store;

    public abstract FrameworkElement Build();
    public virtual void Refresh() { }
    public virtual void Dispose() { }
}

/// <summary>Gives a page (or the header) the room there is. When that's less than the page needs (a small window), the page is drawn
/// smaller as a whole instead of scrolling.</summary>
internal sealed class FitBox : Decorator
{
    /// <summary>The narrowest a page is laid out; below it, it shrinks.</summary>
    private const double DesignWidth = 1700;

    private double _scale = 1;

    protected override Size MeasureOverride(Size available)
    {
        if (Child is not { } child) return default;
        if (double.IsInfinity(available.Width))
        {
            _scale = 1;
            child.Measure(available);
            return child.DesiredSize;
        }
        _scale = Math.Min(1, available.Width / DesignWidth);
        if (double.IsInfinity(available.Height))
        {
            child.Measure(new Size(available.Width / _scale, double.PositiveInfinity));
            return new Size(available.Width, child.DesiredSize.Height * _scale);
        }
        // Smaller also means wider, which can need less height (text wraps less): close in on the scale that fits.
        for (var i = 0; i < 4; i++)
        {
            child.Measure(new Size(available.Width / _scale, double.PositiveInfinity));
            var needed = child.DesiredSize.Height * _scale;
            if (needed <= available.Height + 0.5) break;
            _scale *= available.Height / needed;
        }
        child.Measure(new Size(available.Width / _scale, available.Height / _scale));
        return available;
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (Child is not { } child) return final;
        child.RenderTransform = _scale < 1 ? new ScaleTransform(_scale, _scale) : Transform.Identity;
        child.Arrange(new Rect(0, 0, final.Width / _scale, final.Height / _scale));
        return final;
    }
}

/// <summary>Takes the room that's left and asks for no more than <see cref="FrameworkElement.MinHeight"/>, so what's in it
/// never makes the page shrink: a picture that adapts, a list that shows as many rows as fit. With <see cref="Shrinks"/>
/// the content is drawn smaller until it fits, centred.</summary>
internal sealed class Remainder : Decorator
{
    public bool Shrinks { get; init; }

    private double _scale = 1;

    protected override Size MeasureOverride(Size available)
    {
        if (Child is not { } child) return default;
        if (double.IsInfinity(available.Height))
        {
            child.Measure(available);
            return new Size(child.DesiredSize.Width, 0);
        }
        _scale = 1;
        if (!Shrinks)
        {
            child.Measure(available);
            return new Size(child.DesiredSize.Width, Math.Min(child.DesiredSize.Height, available.Height));
        }
        child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = child.DesiredSize;
        if (size.Width > 0 && size.Height > 0) _scale = Math.Min(1, Math.Min(available.Width / size.Width, available.Height / size.Height));
        return new Size(size.Width * _scale, size.Height * _scale);
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (Child is not { } child) return final;
        if (!Shrinks)
        {
            child.Arrange(new Rect(final));
            return final;
        }
        var size = child.DesiredSize;
        child.RenderTransform = _scale < 1 ? new ScaleTransform(_scale, _scale) : Transform.Identity;
        child.Arrange(new Rect((final.Width - size.Width * _scale) / 2, (final.Height - size.Height * _scale) / 2, size.Width, size.Height));
        return final;
    }
}

/// <summary>A part of a page rebuilt only when its key changes.</summary>
internal sealed class Region
{
    private string? _key;

    public Border Host { get; } = new();

    /// <summary>Builds the content when <paramref name="key"/> differs from last time; null content hides it.</summary>
    public void Show(string key, Func<UIElement?> build)
    {
        if (key == _key) return;
        _key = key;
        var content = build();
        Host.Child = content;
        Host.Visibility = content is null ? Visibility.Collapsed : Visibility.Visible;
    }

    public void Hide() => Show("\0hidden", () => null);
}
