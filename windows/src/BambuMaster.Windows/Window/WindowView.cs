using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using BambuMaster.Core;
using BambuMaster.Core.App;
using BambuMaster.Core.Model;
using BambuMaster.Core.Protocol;
using BambuMaster.Platform;
using BambuMaster.Theme;
using BambuMaster.TrayPanel;

namespace BambuMaster.AppWindow;

/// <summary>
/// The main window's content: the title bar, the header (the app's name, the pages as a row of tabs, the printer and its
/// state, Settings) and the page, which fills the rest and never scrolls. Lives in <see cref="MainWindow"/>, or alone for
/// <c>--snapshot</c>. Follows the store while live and redraws at most once per dispatcher turn.
/// </summary>
public sealed class WindowView : Border, IDisposable
{
    /// <summary>The title bar's height, and the window's drag area.</summary>
    public const double TitleHeight = 34;
    /// <summary>The header's menu, printer and Settings bars.</summary>
    public const double HeaderBar = 38;

    private readonly PrinterStore _store;
    private readonly AppSettings _settings;
    private readonly WindowServices _services;
    private readonly bool _animate;
    private readonly HashSet<PrinterSession> _watched = [];
    private readonly Dictionary<AppPage, NavItem> _nav = [];
    private WindowContext _ctx = null!;
    private Border _pageHost = null!;
    private Region _printer = null!;
    private AccessibleGroup _layer = null!;
    private Grid _root = null!;
    private FrameworkElement _headerBox = null!;
    /// <summary>The dialog over the header and the page (DesignMaster: black at 50 %), while one is up.</summary>
    private Border? _dialog;
    private TextBlock _maximize = null!;
    private ChromeButton _maximizeButton = null!;
    private Page? _page;
    private FrameworkElement? _pageRoot;
    private string _route = "";
    /// <summary>Pages kept after they were left, by route, so going back shows them at once instead of building them
    /// again (measured 100–150 ms a switch). Only pages with nothing running of their own; at most <see cref="KeptPages"/>.</summary>
    private readonly List<(string Route, Page Page, FrameworkElement Root)> _kept = [];
    private const int KeptPages = 8;
    private bool _pending;
    private bool _live = true;

    public WindowView(PrinterStore store, AppSettings settings, WindowServices services, ThemeVariant variant, bool animate)
    {
        _store = store;
        _settings = settings;
        _services = services;
        _animate = animate;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        // Display: glyphs snapped to the pixel grid, as Windows' own apps draw small text (Ideal blurs 11–13 px text).
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Variant = variant;
        Build();
        store.PropertyChanged += OnChanged;
        store.Activity.Changed += OnActivityChanged;
        ((INotifyCollectionChanged)store.Sessions).CollectionChanged += OnSessionsChanged;
        Watch();
    }

    public ThemeVariant Variant { get; private set; }
    public ResourceDictionary Theme { get; private set; } = null!;

    /// <summary>The page the menu has selected.</summary>
    public AppPage Section { get; private set; } = AppPage.Printer;

    /// <summary>The Printer page shows setup for another printer.</summary>
    public bool AddingPrinter { get; private set; }

    /// <summary>A printer found on the network, picked in the panel to set up.</summary>
    public DiscoveredPrinter? SetupCandidate { get; private set; }

    /// <summary>Ctrl+W.</summary>
    public event Action? CloseRequested;

    /// <summary>Follows the store; off while the window is hidden.</summary>
    public bool IsLive
    {
        get => _live;
        set
        {
            _live = value;
            if (value) Refresh();
        }
    }

    /// <summary>The window is maximized: its button restores it.</summary>
    public bool Maximized
    {
        set
        {
            _maximize.Text = value ? "\uE923" : "\uE922";
            var name = value ? Loc.T("Restore") : Loc.T("Maximize");
            AutomationProperties.SetName(_maximizeButton, name);
            Ui.Tip(_maximizeButton, name);
        }
    }

    public void Show(AppPage page)
    {
        Section = page;
        AddingPrinter = false;
        SetupCandidate = null;
        Refresh();
    }

    /// <summary>Opens setup for another printer, prefilled with one found on the network when given.</summary>
    public void AddPrinter(DiscoveredPrinter? candidate)
    {
        Section = AppPage.Printer;
        AddingPrinter = true;
        SetupCandidate = candidate;
        Refresh();
    }

    /// <summary>Follows a change of the Windows theme or of Settings → Appearance: rebuilds the window and its page, and
    /// puts the keyboard focus back (a mode picked in Settings keeps focus on its drop-down).</summary>
    public void ApplyTheme(ThemeVariant variant)
    {
        if (variant == _look) return;
        var focus = FocusedName();
        Variant = variant;
        _page?.Dispose();
        _page = null;
        // Kept pages were built with the old theme.
        foreach (var (_, page, _) in _kept) page.Dispose();
        _kept.Clear();
        _route = "";
        Build();
        Refresh();
        if (focus is not null) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Refocus(focus));
    }

    /// <summary>What the window was built for.</summary>
    private ThemeVariant? _look;

    /// <summary>The screen reader name of the control with keyboard focus in this view, if it has one.</summary>
    private string? FocusedName() =>
        Keyboard.FocusedElement is DependencyObject focused && IsAncestorOf(focused) && AutomationProperties.GetName(focused) is { Length: > 0 } name
            ? name : null;

    /// <summary>Focuses the first control named <paramref name="name"/> again, in the rebuilt view.</summary>
    private void Refocus(string name)
    {
        static UIElement? Find(DependencyObject parent, string name)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is UIElement { Focusable: true, IsVisible: true } element && AutomationProperties.GetName(element) == name) return element;
                if (Find(child, name) is { } found) return found;
            }
            return null;
        }
        Find(this, name)?.Focus();
    }

    // MARK: Building

    private void Build()
    {
        _look = Variant;
        Theme = WindowTheme.Create(Variant);
        Resources.MergedDictionaries.Clear();
        Resources.MergedDictionaries.Add(Theme);
        SetResourceReference(TextElement.FontFamilyProperty, ThemeKeys.FontText);
        SetResourceReference(TextElement.ForegroundProperty, ThemeKeys.TextPrimary);
        SetResourceReference(BackgroundProperty, WindowKeys.WindowBackground);
        var dark = ThemeResources.IsDark(Variant);
        var panel = new PanelContext
        {
            Store = _store, Settings = _settings, Theme = Theme, Dark = dark, Animate = _animate,
            Navigate = (destination, printer) => Go(destination, printer),
            Quit = () => { }, ShowsAll = () => false, SetShowsAll = _ => { },
        };
        _ctx = new WindowContext
        {
            Store = _store, Settings = _settings, Services = _services, Theme = Theme, Dark = dark, Animate = _animate,
            Show = Show, AddPrinter = AddPrinter, Panel = panel,
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(TitleHeight) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(Ui.At(TitleBar(), 0, 0));
        _headerBox = new FitBox { Child = Header() };
        root.Children.Add(Ui.At(_headerBox, 0, 1));
        _pageHost = new Border { Margin = new Thickness(24, 0, 24, 24) };
        // A group named after the page, so screen readers say where they are on the way in, and the page's buttons
        // aren't mistaken for the menu's (the printer picker and an All Printers card share the printer's name).
        _layer = new AccessibleGroup { Child = _pageHost };
        root.Children.Add(Ui.At(_layer, 0, 2));
        Child = _root = root;
        // A theme change rebuilds the view under an open dialog: it moves to the new one.
        if (_dialog is not null) AttachDialog();
    }

    /// <summary>The app's icon at <paramref name="size"/>; the printer glyph only without the file.</summary>
    private static FrameworkElement Logo(double size)
    {
        FrameworkElement mark = W.AppIcon((int)size * 2) is { } icon
            ? new DecorativeImage { Source = icon, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center }
            : Icons.Glyph(Icons.Printer, size * 0.85, null, Palette.Brush(Palette.Tint));
        RenderOptions.SetBitmapScalingMode(mark, BitmapScalingMode.HighQuality);
        return mark;
    }

    /// <summary>The window's caption: the app's icon and name on the left, minimize, maximize and close on the right.</summary>
    private Border TitleBar()
    {
        var mark = Logo(18);
        mark.Margin = new Thickness(16, 0, 10, 0);
        var grid = Ui.Columns("Auto", "*", "Auto", "Auto", "Auto");
        grid.Children.Add(Ui.At(mark, 0));
        grid.Children.Add(Ui.At(Ui.Text($"BambuMaster v{AppVersion.Number}", 12, null, ThemeKeys.TextSecondary), 1));
        grid.Children.Add(Ui.At(CaptionButton("\uE921", Loc.T("Minimize"), SystemCommands.MinimizeWindow, out _), 2));
        _maximizeButton = CaptionButton("\uE922", Loc.T("Maximize"), window =>
        {
            if (window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(window);
            else SystemCommands.MaximizeWindow(window);
        }, out _maximize);
        grid.Children.Add(Ui.At(_maximizeButton, 3));
        grid.Children.Add(Ui.At(CaptionButton("\uE8BB", Loc.T("Close"), SystemCommands.CloseWindow, out _, WindowKeys.CloseHover), 4));
        var bar = new Border { Child = grid, BorderThickness = new Thickness(0, 0, 0, 1) };
        bar.SetResourceReference(BackgroundProperty, WindowKeys.TitleBar);
        bar.SetResourceReference(BorderBrushProperty, ThemeKeys.CardStroke);
        return bar;
    }

    private ChromeButton CaptionButton(string glyph, string name, Action<Window> click, out TextBlock icon, string hover = WindowKeys.NavHover)
    {
        icon = Icons.Glyph(glyph, 10, ThemeKeys.TextPrimary);
        var button = new ChromeButton
        {
            Width = 46, Height = TitleHeight - 1, Padding = new Thickness(0), CornerRadius = new CornerRadius(0), Content = icon,
            Look = new ButtonLook(null, hover, WindowKeys.NavPressed),
        };
        AutomationProperties.SetName(button, name);
        Ui.Tip(button, name);
        WindowChrome.SetIsHitTestVisibleInChrome(button, true);
        button.Click += (_, _) => { if (Window.GetWindow(this) is { } window) click(window); };
        return button;
    }

    /// <summary>The app's name and version, the pages, the printer, and Settings on its own at the far right.</summary>
    private Grid Header()
    {
        var name = Ui.Text("BambuMaster", 18, FontWeights.Bold, ThemeKeys.TextLink);
        // "Version 123 · 2026-12-31": the release and the day it was built.
        var version = Ui.Text(AppVersion.Date is { } date ? $"Version {AppVersion.Number} · {date}" : $"Version {AppVersion.Number}", 12, null, ThemeKeys.TextTertiary);
        var titles = new StackPanel { Margin = new Thickness(12, 0, 22, 0), VerticalAlignment = VerticalAlignment.Center, Children = { name, version } };
        _nav.Clear();
        _printer = new Region();
        _printer.Host.Margin = new Thickness(12, 0, 12, 0);
        var header = Ui.Columns("Auto", "Auto", "Auto", "*", "Auto", "Auto");
        header.Margin = new Thickness(24, 14, 24, 18);
        header.Children.Add(Ui.At(Logo(38), 0));
        header.Children.Add(Ui.At(titles, 1));
        header.Children.Add(Ui.At(Tabs("BambuMaster", AppPages.Order.Where(page => page != AppPage.Settings)), 2));
        header.Children.Add(Ui.At(_printer.Host, 4));
        header.Children.Add(Ui.At(Tabs(Loc.T("Settings"), [AppPage.Settings]), 5));
        return header;
    }

    /// <summary>Pages side by side in a rounded bar.</summary>
    private Border Tabs(string name, IEnumerable<AppPage> pages)
    {
        var list = new NavList { Orientation = Orientation.Horizontal };
        KeyboardNavigation.SetDirectionalNavigation(list, KeyboardNavigationMode.Contained);
        AutomationProperties.SetName(list, name);
        foreach (var page in pages)
        {
            var item = new NavItem(page);
            item.Click += (_, _) => Show(page);
            _nav[page] = item;
            list.Children.Add(item);
        }
        return HeaderPill(list, new Thickness(2));
    }

    /// <summary>The rounded bar the header's parts sit in: 38 high, its tabs 32.</summary>
    internal static Border HeaderPill(UIElement child, Thickness padding)
    {
        var pill = new Border { Child = child, Height = HeaderBar, CornerRadius = Metrics.Tile, Padding = padding, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
        Ui.Tint(pill, null);
        return pill;
    }

    // MARK: Routing

    /// <summary>What the selected page shows now.</summary>
    private (string Route, Func<Page> Make) Route()
    {
        var store = _store;
        var multiple = store.HasMultiplePrinters;
        var configured = store.IsConfigured;
        var id = store.Current?.Id ?? "";
        Page Printer() => new PrinterPage(_ctx);
        Page Setup() => new SetupPage(_ctx, SetupCandidate);
        return Section switch
        {
            AppPage.Fleet when multiple && !AddingPrinter => ("fleet", () => new FleetPage(_ctx)),
            AppPage.Fleet or AppPage.Printer when configured && !AddingPrinter => ("printer|" + id, Printer),
            AppPage.Fleet or AppPage.Printer => ("setup|" + SetupCandidate?.Serial, Setup),
            AppPage.Filament => ("filament", () => new FilamentPage(_ctx)),
            AppPage.Tray => ("tray", () => new TrayPage(_ctx)),
            AppPage.Notifications => ("notifications", () => new NotificationsPage(_ctx)),
            AppPage.Widgets => ("widgets", () => new WidgetsPage(_ctx)),
            AppPage.Settings => ("settings", () => new SettingsPage(_ctx)),
            _ => ("activity", () => new ActivityPage(_ctx)),
        };
    }

    /// <summary>Opens the page a panel button leads to.</summary>
    public void Go(PanelDestination destination, DiscoveredPrinter? printer)
    {
        switch (destination)
        {
            case PanelDestination.Settings: Show(AppPage.Settings); break;
            case PanelDestination.Printers: Show(AppPage.Printer); break;
            case PanelDestination.AddPrinter or PanelDestination.Setup: AddPrinter(printer); break;
            default: Show(AppPage.Printer); break;
        }
    }

    /// <summary>Pages that only show what the store says, with no timer, animation or setup state of their own.</summary>
    private static bool Keepable(Page page) =>
        page is PrinterPage or FleetPage or FilamentPage or NotificationsPage or SettingsPage;

    // MARK: Updating

    /// <summary>Redraws from the store: the header and the page (a new one when the route changed).</summary>
    public void Refresh()
    {
        _pending = false;
        var (route, make) = Route();
        if (route != _route || _page is null)
        {
            if (_page is not null && _pageRoot is not null && Keepable(_page))
            {
                _kept.Add((_route, _page, _pageRoot));
                if (_kept.Count > KeptPages)
                {
                    _kept[0].Page.Dispose();
                    _kept.RemoveAt(0);
                }
            }
            else _page?.Dispose();
            _route = route;
            var kept = _kept.FindIndex(k => k.Route == route);
            if (kept >= 0)
            {
                (_, _page, _pageRoot) = _kept[kept];
                _kept.RemoveAt(kept);
            }
            else
            {
                _page = make();
                _pageRoot = _page.Build();
                _pageRoot = new FitBox { Child = _pageRoot };
            }
            _pageHost.Child = _pageRoot;
            AutomationProperties.SetName(_layer, Section == AppPage.Fleet && !_store.HasMultiplePrinters ? AppPage.Printer.Title() : Section.Title());
        }
        FillHeader();
        _page.Refresh();
    }

    private void FillHeader()
    {
        var multiple = _store.HasMultiplePrinters;
        var shown = Section == AppPage.Fleet && !multiple ? AppPage.Printer : Section;
        foreach (var (page, item) in _nav)
        {
            item.Visibility = page == AppPage.Fleet && !multiple ? Visibility.Collapsed : Visibility.Visible;
            item.Showing = page == shown;
        }
        var current = _store.Current;
        var name = current?.Config.Name ?? Loc.T("No printer");
        var line = StateLine();
        _printer.Show($"{current?.Id}|{name}|{line}|{multiple}|{(current is null ? "" : Dot(current))}", () => multiple && current is not null
            ? new PrinterPicker(_ctx, current, PrinterLine(current, name, line))
            : Ui.ReadAsOne(HeaderPill(PrinterLine(current, name, line), new Thickness(14, 0, 14, 0)), $"{name}, {line}"));
    }

    /// <summary>"● H2C  Printing · 57%".</summary>
    private static StackPanel PrinterLine(PrinterSession? current, string name, string line)
    {
        var dot = new Ellipse { Width = 8, Height = 8, Fill = Palette.Brush(current is null ? Palette.Idle : Dot(current)), Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var title = Ui.Text(name, 13, FontWeights.SemiBold);
        title.MaxWidth = 180;
        var state = Ui.Text(line, 13, null, ThemeKeys.TextSecondary);
        state.MaxWidth = 220;
        state.Margin = new Thickness(8, 0, 0, 0);
        return new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { dot, title, state } };
    }

    internal static Color Dot(PrinterSession session)
    {
        if (session.Status is not { } status || !session.IsOnline)
            return session.Phase is PrinterConnection.Phase.Connecting ? Palette.Paused : Palette.WithAlpha(Palette.Failed, 0.8);
        return Palette.For(status);
    }

    private string StateLine()
    {
        if (!_store.IsConfigured) return Loc.T("Set up to begin");
        if (_store.Current is not { Status: { } s, IsOnline: true }) return _store.LinkSummary;
        return s.State.IsActive() ? $"{s.State.Title()} · {s.Progress}%" : s.State.Title();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_live || _pending) return;
        _pending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, () => { if (_pending) Refresh(); });
    }

    /// <summary>The activity log got an entry or was cleared: only its page shows it, so only that page redraws.</summary>
    private void OnActivityChanged()
    {
        if (_page is ActivityPage) OnChanged(_store.Activity, new PropertyChangedEventArgs(null));
    }

    private void OnSessionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Watch();
        OnChanged(sender, new PropertyChangedEventArgs(null));
    }

    private void Watch()
    {
        var now = _store.Sessions.ToHashSet();
        foreach (var gone in _watched.Except(now).ToList())
        {
            gone.PropertyChanged -= OnChanged;
            _watched.Remove(gone);
        }
        foreach (var added in now.Except(_watched).ToList())
        {
            added.PropertyChanged += OnChanged;
            _watched.Add(added);
        }
    }

    // MARK: Dialogs

    /// <summary>Puts <paramref name="box"/> over the header and the page, dimmed, and disables what's under it; false when a
    /// dialog is already up (the caller then opens its own window).</summary>
    internal bool BeginDialog(FrameworkElement box)
    {
        if (_dialog is not null) return false;
        _dialog = new Border { Background = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)), Child = box };
        AttachDialog();
        return true;
    }

    internal void EndDialog()
    {
        if (_dialog is null) return;
        _root.Children.Remove(_dialog);
        _dialog.Child = null;
        _dialog = null;
        _headerBox.IsEnabled = _layer.IsEnabled = true;
    }

    private void AttachDialog()
    {
        (_dialog!.Parent as System.Windows.Controls.Panel)?.Children.Remove(_dialog);
        Grid.SetRow(_dialog, 1);
        Grid.SetRowSpan(_dialog, 2);
        _root.Children.Add(_dialog);
        _headerBox.IsEnabled = _layer.IsEnabled = false;
    }

    // MARK: Keyboard

    /// <summary>The menu shortcuts with Ctrl: pages (Ctrl+0…9), Settings (Ctrl+,), Refresh (Ctrl+R), the chamber
    /// light (Ctrl+L), the camera (Ctrl+K), and Ctrl+W to close.</summary>
    public bool HandleShortcut(Key key, ModifierKeys modifiers)
    {
        // Nothing moves under a dialog.
        if (modifiers != ModifierKeys.Control || _dialog is not null) return false;
        var digit = key switch
        {
            >= Key.D0 and <= Key.D9 => (char)('0' + (key - Key.D0)),
            >= Key.NumPad0 and <= Key.NumPad9 => (char)('0' + (key - Key.NumPad0)),
            _ => '\0',
        };
        if (digit != '\0')
        {
            if (AppPages.Order.FirstOrDefault(p => p.Shortcut() == digit) is var page && page.Shortcut() == digit
                && (page != AppPage.Fleet || _store.HasMultiplePrinters))
            {
                Show(page);
                return true;
            }
            return false;
        }
        switch (key)
        {
            case Key.OemComma:
                Show(AppPage.Settings);
                return true;
            case Key.R:
                _store.Refresh();
                return true;
            case Key.L:
                if (_store.Current is { IsOnline: true, Status.ChamberLightOn: not null }) _store.ToggleLight();
                return true;
            case Key.K:
                if (_store.Current is not { ShowsCamera: true } session) return false;
                if (!_services.Offscreen) CameraViews.CameraWindow.Show(session);
                return true;
            case Key.W:
                CloseRequested?.Invoke();
                return true;
            default:
                return false;
        }
    }

    public void Dispose()
    {
        _store.PropertyChanged -= OnChanged;
        _store.Activity.Changed -= OnActivityChanged;
        ((INotifyCollectionChanged)_store.Sessions).CollectionChanged -= OnSessionsChanged;
        foreach (var session in _watched) session.PropertyChanged -= OnChanged;
        _watched.Clear();
        _page?.Dispose();
        _page = null;
        foreach (var (_, page, _) in _kept) page.Dispose();
        _kept.Clear();
        _live = false;
    }

    /// <summary>One page in the menu; the one on show carries the gradient.</summary>
    private sealed class NavItem : ChromeButton
    {
        private readonly TextBlock _label;

        public NavItem(AppPage page)
        {
            _label = Ui.Text(page.Title(), 13);
            if (page == AppPage.Settings)
            {
                var glyph = Icons.Glyph(page.Glyph(), 13);
                glyph.Margin = new Thickness(0, 0, 8, 0);
                // The gear takes the label's colour, picked or not.
                glyph.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(TextBlock.Foreground)) { Source = _label });
                Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { glyph, _label } };
            }
            else Content = _label;
            Height = 32;
            CornerRadius = new CornerRadius(9);
            Padding = new Thickness(16, 0, 16, 1);
            Margin = new Thickness(1, 0, 1, 0);
            var shortcut = $"Ctrl+{page.Shortcut()}";
            AutomationProperties.SetName(this, page.Title());
            AutomationProperties.SetAcceleratorKey(this, shortcut);
            Ui.Tip(this, $"{page.Title()} ({shortcut})");
            // A list item screen readers call selected when it's the page on show.
            Role = AutomationControlType.ListItem;
            Paint(false);
        }

        public bool Showing
        {
            get => Selected == true;
            set
            {
                if (Showing == value) return;
                Paint(value);
            }
        }

        private void Paint(bool showing)
        {
            Selected = showing;
            _label.FontWeight = showing ? FontWeights.SemiBold : FontWeights.Normal;
            _label.SetResourceReference(TextBlock.ForegroundProperty, showing ? ThemeKeys.TextOnAccent : ThemeKeys.TextSecondary);
            Look = showing
                ? new ButtonLook(ThemeKeys.AccentFill, ThemeKeys.AccentFill, ThemeKeys.AccentPressed)
                : new ButtonLook(null, WindowKeys.NavHover, WindowKeys.NavPressed);
        }
    }

    /// <summary>A row of pages: a list to screen readers.</summary>
    private sealed class NavList : StackPanel
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new GroupPeer(this, AutomationControlType.List);
    }
}

/// <summary>The printer switcher in the header: its name and state; a click lists every printer and "Add Printer…".</summary>
internal sealed class PrinterPicker : ChromeButton
{
    public PrinterPicker(WindowContext ctx, PrinterSession current, StackPanel line)
    {
        var chevron = Icons.Glyph(Icons.ChevronDown, 10);
        chevron.Margin = new Thickness(10, 1, 0, 0);
        line.Children.Add(chevron);
        Content = line;
        Look = ButtonLook.Card;
        CornerRadius = Metrics.Tile;
        Height = WindowView.HeaderBar;
        Padding = new Thickness(14, 0, 14, 0);
        Expanded = false;
        AutomationProperties.SetName(this, current.Config.Name);
        AutomationProperties.SetItemStatus(this, current.ShortState);
        Ui.Tip(this, Loc.T("Choose a printer"));
        Click += (_, _) =>
        {
            var store = ctx.Store;
            var entries = store.Sessions.Select(s => new MenuEntry(Loc.F("%@ — %@", s.Config.Name, s.ShortState), () => store.Select(s.Id),
                Checked: s.Id == store.Current?.Id)).ToList();
            entries.Add(MenuEntry.Separator);
            entries.Add(new MenuEntry(Loc.T("Add Printer…"), () => ctx.AddPrinter(null)));
            MenuPopup.Show(this, ctx.Theme, entries);
        };
    }
}
