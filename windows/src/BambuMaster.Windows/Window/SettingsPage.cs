using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using BambuMaster.Core;
using BambuMaster.Core.App;
using BambuMaster.Platform;
using BambuMaster.Theme;
using BambuMaster.TrayPanel;

namespace BambuMaster.AppWindow;

/// <summary>The app's preferences (DesignMaster's Settings): General (starting with Windows, the language), Appearance
/// (the theme), Updates (the version and the check, #44), then the camera and the print controls.</summary>
internal sealed class SettingsPage(WindowContext ctx) : Page(ctx)
{
    private readonly Region _startupNote = new();
    private readonly Region _languageNote = new();
    private readonly Region _cameraMore = new();
    private ToggleSwitch _signIn = null!;
    private TextBlock _signInError = null!;
    private Dropdown _language = null!;
    private ChromeButton _check = null!;

    public override FrameworkElement Build()
    {
        // DesignMaster's Settings: General, Appearance, then the app's own cards, each a list of rows.
        _signIn = ToggleSwitch.For(Loc.T("Start with Windows"), OpensAtSignIn(), SetOpensAtSignIn);
        _signInError = W.Note("");
        _signInError.Foreground = Ctx.Ink(Palette.Failed);
        _signInError.Visibility = Visibility.Collapsed;
        _language = new Dropdown(Loc.T("Language"), Ctx.Theme, LanguageEntries);
        var general = W.Group(Loc.T("General"), "\uE713", W.Settings(
            W.Setting(Loc.T("Start with Windows"),
                Loc.T("At sign-in BambuMaster starts in the notification area only. Open it from the Start menu or the tray icon to see this window."),
                _signIn, more: [_startupNote.Host, _signInError]),
            W.Setting(Loc.T("Language"), null, _language, more: [_languageNote.Host])));

        var appearance = W.Group(Loc.T("Appearance"), Icons.ColorPalette, W.Settings(
            W.Setting(Loc.T("Theme"), null, W.Choice(Loc.T("Theme"),
                Enum.GetValues<AppearanceMode>().Select(mode => (mode, mode.Title())).ToList(),
                () => AppTheme.Mode, mode => AppTheme.Mode = mode), controlBelow: true)));

        var updates = W.Group(Loc.T("Updates"), "\uE895", W.Settings(
            W.Setting(Loc.F("Version %@", AppVersion.Number), UpdatesNote(), UpdatesButton())));

        var camera = W.Group(Loc.T("Camera"), Icons.Camera, new StackPanel { Children = { W.Settings(
            W.Setting(Loc.T("Show the printer camera"),
                Loc.T("Turn the camera on for each printer too, in the printer's settings on its Printer page. While it's off, the camera is hidden everywhere: the Printer page, the tray panel and the menus."),
                ToggleSwitch.For(Loc.T("Show the printer camera"), Store.CameraEnabled, on => { Store.CameraEnabled = on; Refresh(); }))), _cameraMore.Host } });

        var controls = W.Group(Loc.T("Controls"), "\uE7C9", W.Settings(
            W.Setting(Loc.T("Ask before stopping a print"),
                Loc.T("Pause, stop and speed changes need **LAN Only** mode with **Developer Mode** on the printer (Settings → Network on its screen). Reading status and the chamber light work in any mode."),
                ToggleSwitch.For(Loc.T("Ask before stopping a print"), Store.ConfirmStop, on => Store.ConfirmStop = on))));

        var bottom = W.Side((camera, 1), (controls, 1));
        bottom.Margin = new Thickness(0, W.Gap, 0, 0);
        return W.Rows((W.Side((general, 1), (appearance, 1), (updates, 1)), W.Star), (bottom, W.Star));
    }

    public override void Refresh()
    {
        var disabled = !Ctx.Services.Offscreen && SafeRead(() => Registration.StartupDisabledByUser);
        _startupNote.Show(disabled.ToString(), () => disabled
            ? W.InfoBar(Palette.Paused, Icons.Warning, Loc.T("BambuMaster is turned off in Startup apps, so it won't open at sign-in."), Ctx,
                W.Button(Loc.T("Open Startup Apps"), () => W.Open("ms-settings:startupapps"), small: true))
            : null);

        var chosen = Ctx.Settings.Get<string>(WindowSettings.Language);
        var system = SystemLanguage();
        _language.Text = chosen is null ? Loc.F("System (%@)", LanguageName(system)) : LanguageName(chosen);
        var target = chosen ?? system;
        _languageNote.Show($"{target}|{Loc.Language}", () =>
        {
            if (target == Loc.Language)
                return W.Note(Loc.T("BambuMaster follows the language of Windows unless you pick another one here."));
            var row = Ui.Columns("*", "Auto");
            var note = W.Note(Loc.F("BambuMaster switches to %@ when it restarts.", LanguageName(target)));
            note.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(Ui.At(note, 0));
            if (Ctx.Services.Restart is { } restart)
            {
                var button = W.Button(Loc.T("Restart Now"), restart, small: true);
                button.Margin = new Thickness(12, 0, 0, 0);
                row.Children.Add(Ui.At(button, 1));
            }
            return row;
        });

        var cameraOn = Store.CameraEnabled;
        // A second row under the first, with its line, while the camera is on.
        _cameraMore.Show(cameraOn.ToString(), () => cameraOn ? KeepCameraRow() : null);

    }

    // MARK: Updates

    private string UpdatesNote()
    {
        if (Ctx.Services.Updates is { Installed: false })
            return Loc.T("This copy wasn't installed with the installer, so it doesn't update itself.");
        return AppVersion.Date is { } date
            ? Loc.F("Released %@. New versions install by themselves while the BambuMaster window is closed.", date)
            : Loc.T("New versions install by themselves while the BambuMaster window is closed.");
    }

    /// <summary>"Check for Updates", with the answer shown in the button until the next check.</summary>
    private ChromeButton UpdatesButton()
    {
        _check = W.Button(UpdatesText(), CheckOrOpen, small: true);
        if (Ctx.Services.Updates is { } updater)
        {
            void Changed() => ShowUpdateState();
            _check.Loaded += (_, _) => { updater.Changed -= Changed; updater.Changed += Changed; ShowUpdateState(); };
            _check.Unloaded += (_, _) => updater.Changed -= Changed;
        }
        else _check.IsEnabled = false;
        return _check;
    }

    private void CheckOrOpen()
    {
        if (Ctx.Services.Updates is not { } updater) return;
        if (updater.State is UpdateState.Available or UpdateState.Blocked) W.Open(updater.Page);
        else _ = updater.CheckAsync();
    }

    private void ShowUpdateState()
    {
        var text = UpdatesText();
        if (_check.Content is TextBlock label) label.Text = text;
        AutomationProperties.SetName(_check, text);
        _check.IsEnabled = Ctx.Services.Updates?.State is not (UpdateState.Checking or UpdateState.Downloading);
    }

    private string UpdatesText()
    {
        var updater = Ctx.Services.Updates;
        var offered = updater?.Offered?.ToString(CultureInfo.InvariantCulture) ?? "";
        return updater?.State switch
        {
            UpdateState.Checking => Loc.T("Checking…"),
            UpdateState.UpToDate => Loc.T("Up to date"),
            UpdateState.Downloading => Loc.T("Downloading…"),
            UpdateState.Ready => Loc.F("Version %@ is ready", offered),
            UpdateState.Available => Loc.F("Version %@ is out", offered),
            UpdateState.Failed => Loc.T("Couldn't check"),
            UpdateState.Blocked => Loc.F("Version %@ failed the signature check", offered),
            _ => Loc.T("Check for Updates"),
        };
    }

    private FrameworkElement KeepCameraRow()
    {
        var row = new Border
        {
            Padding = new Thickness(0, 12, 0, 12), BorderThickness = new Thickness(0, 1, 0, 0),
            Child = W.Setting(Loc.T("Keep the camera connected during prints"),
                Loc.T("The picture shows at once when you open it, but the stream runs for the whole print and uses one of the printer's few camera connections, so Bambu Handy or Bambu Studio may not get the camera meanwhile."),
                ToggleSwitch.For(Loc.T("Keep the camera connected during prints"), Store.CameraStaysOnWhilePrinting, on => Store.CameraStaysOnWhilePrinting = on)),
        };
        row.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.Divider);
        return row;
    }

    // MARK: Open at sign-in

    private bool OpensAtSignIn() => !Ctx.Services.Offscreen && SafeRead(() => Registration.OpensAtSignIn);

    private static bool SafeRead(Func<bool> read)
    {
        try { return read(); }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException or InvalidOperationException)
        {
            return false;
        }
    }

    private void SetOpensAtSignIn(bool on)
    {
        if (Ctx.Services.Offscreen) return;
        try
        {
            Registration.OpensAtSignIn = on;
            _signInError.Visibility = Visibility.Collapsed;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException or InvalidOperationException)
        {
            _signInError.Text = e.Message;
            _signInError.Visibility = Visibility.Visible;
            _signIn.IsChecked = OpensAtSignIn();
        }
        Refresh();
    }

    // MARK: Language

    /// <summary>The catalog language Windows asks for, as the app picked it at launch without an override.</summary>
    private static string SystemLanguage() => LanguageMatch.Current(CultureInfo.CurrentUICulture);

    /// <summary>"Deutsch", "Português (Brasil)", "中文（简体）": each language by its own name, capitalised.</summary>
    public static string LanguageName(string code)
    {
        try
        {
            var culture = CultureInfo.GetCultureInfo(code);
            var name = culture.NativeName;
            return name.Length == 0 ? code : char.ToUpper(name[0], culture) + name[1..];
        }
        catch (CultureNotFoundException)
        {
            return code;
        }
    }

    private IReadOnlyList<MenuEntry> LanguageEntries()
    {
        var chosen = Ctx.Settings.Get<string>(WindowSettings.Language);
        var entries = new List<MenuEntry>
        {
            new(Loc.F("System (%@)", LanguageName(SystemLanguage())), () => Choose(null), chosen is null),
            MenuEntry.Separator,
        };
        entries.AddRange(LanguageMatch.Available
            .OrderBy(LanguageName, StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase))
            .Select(code => new MenuEntry(LanguageName(code), () => Choose(code), code == chosen)));
        return entries;
    }

    private void Choose(string? code)
    {
        Ctx.Settings.Set(WindowSettings.Language, code);
        Refresh();
    }
}

/// <summary>The catalog's languages and Windows' choice among them. Loaded once, like the app's own <see cref="Strings"/>.</summary>
internal static class LanguageMatch
{
    /// <summary>The app's own catalog when it's loaded (its language list is the whole catalog's); otherwise read once.</summary>
    private static readonly Lazy<Strings> Catalog = new(() => Strings.Current ?? Strings.Load());

    public static IReadOnlyList<string> Available => Catalog.Value.Languages;

    public static string Current(CultureInfo culture) => Catalog.Value.Match(culture);
}
