using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using BambuMaster.Core.App;
using BambuMaster.Core.Protocol;
using BambuMaster.Theme;
using BambuMaster.TrayPanel;

namespace BambuMaster.AppWindow;

/// <summary>
/// The main window: the app's own title bar over the header and the pages (<see cref="WindowView"/>), at least 960 × 600,
/// always opened maximized on the screen it was last on. Closing it only hides the app's window: BambuMaster keeps running
/// in the tray.
/// </summary>
public sealed class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly WindowView _view;
    private nint _hwnd;

    public MainWindow(PrinterStore store, AppSettings settings, WindowServices services)
    {
        _settings = settings;
        Title = "BambuMaster";
        MinWidth = 960;
        MinHeight = 600;
        Width = 1040;
        Height = 720;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        UseLayoutRounding = true;
        _view = new WindowView(store, settings, services, AppTheme.Current, animate: true);
        _view.CloseRequested += Close;
        Content = _view;
        UseTheme();

        // The view draws the title bar and its buttons. The one-pixel glass keeps Windows' shadow and rounded corners.
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = WindowView.TitleHeight, GlassFrameThickness = new Thickness(0, 0, 0, 1), UseAeroCaptionButtons = false,
            ResizeBorderThickness = SystemParameters.WindowResizeBorderThickness, CornerRadius = new CornerRadius(0),
        });
        SetResourceReference(BackgroundProperty, WindowKeys.WindowBackground);

        RestoreFrame();
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            ApplyFrame();
        };
        StateChanged += (_, _) => FitMaximized();
        PreviewKeyDown += OnPreviewKeyDown;
        IsVisibleChanged += (_, _) => _view.IsLive = IsVisible;
        // Closing the window only hides the app: nothing on the way out may take it down.
        Closing += (_, _) => Platform.CrashLog.Step("saving the window frame", SaveFrame);
        Closed += (_, _) =>
        {
            AppTheme.Changed -= OnThemeChanged;
            Platform.CrashLog.Step("closing the window", _view.Dispose);
        };
        AppTheme.Changed += OnThemeChanged;
    }

    public WindowView View => _view;

    public void Show(AppPage page) => _view.Show(page);

    public void AddPrinter(DiscoveredPrinter? candidate) => _view.AddPrinter(candidate);

    /// <summary>Brings the window forward, restoring it if minimized.</summary>
    public void Present()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        if (_hwnd != 0) Native.SetForegroundWindow(_hwnd);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        // Ctrl+, etc. Keyboard.Modifiers ignores Alt Gr combinations that type characters.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_view.HandleShortcut(key, Keyboard.Modifiers)) e.Handled = true;
    }

    private void OnThemeChanged()
    {
        _view.ApplyTheme(AppTheme.Current);
        UseTheme();
        FitMaximized();
        if (_hwnd != 0) ApplyFrame();
    }

    /// <summary>The window's resources are the view's, so focus rectangles (in the window's adorner layer) and popups
    /// find their brushes.</summary>
    private void UseTheme()
    {
        Resources.MergedDictionaries.Clear();
        Resources.MergedDictionaries.Add(_view.Theme);
    }

    /// <summary>Windows' own parts of the frame (the shadow, the system menu) follow the theme.</summary>
    private void ApplyFrame()
    {
        Native.SetAttribute(_hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, _view.Variant == ThemeVariant.Dark ? 1 : 0);
        FitMaximized();
    }

    /// <summary>A maximized window with a custom frame hangs its resize border off the screen: pad it back in.</summary>
    private void FitMaximized()
    {
        var border = SystemParameters.WindowResizeBorderThickness;
        var maximized = WindowState == WindowState.Maximized;
        _view.Maximized = maximized;
        _view.Margin = maximized ? new Thickness(border.Left + 4, border.Top + 4, border.Right + 4, border.Bottom + 4) : new Thickness(0);
    }

    // MARK: Frame

    private sealed record Frame(double Left, double Top, double Width, double Height, bool Maximized);

    /// <summary>Back where it was, at least the minimum size, and only if that place is still on a screen (a monitor may
    /// have gone since).</summary>
    private void RestoreFrame()
    {
        Frame? frame;
        try { frame = _settings.Get<Frame>(WindowSettings.Frame); }
        catch (Exception e) when (e is JsonException or NotSupportedException) { frame = null; }
        if (frame is { Width: > 0, Height: > 0 })
        {
            var width = Math.Max(frame.Width, MinWidth);
            var height = Math.Max(frame.Height, MinHeight);
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            var title = new Rect(frame.Left + 40, frame.Top, Math.Max(1, width - 80), WindowView.TitleHeight);
            Width = width;
            Height = height;
            if (screen.IntersectsWith(title))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = frame.Left;
                Top = frame.Top;
            }
        }
        // It always opens maximized (owner, 2026-12-30); the saved frame says on which screen, and the size it restores to.
        WindowState = WindowState.Maximized;
    }

    private void SaveFrame()
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        if (bounds.IsEmpty || double.IsInfinity(bounds.Width)) return;
        _settings.Set(WindowSettings.Frame, new Frame(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized));
    }
}
