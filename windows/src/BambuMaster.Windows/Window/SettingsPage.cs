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

/// <summary>The app's preferences: opening at sign-in, the language, the appearance, the camera and
/// the print controls.</summary>
internal sealed class SettingsPage(WindowContext ctx) : Page(ctx)
{
    private readonly Region _startupNote = new();
    private readonly Region _languageNote = new();
    private readonly Region _cameraMore = new();
    private ToggleSwitch _signIn = null!;
    private TextBlock _signInError = null!;
    private Dropdown _language = null!;
    private Dropdown _mode = null!;

    public override FrameworkElement Build()
    {
        var general = W.Group(Loc.T("General"), "", out var generalBody);
        generalBody.Children.Add(W.Switch(Loc.T("Open at sign-in"), OpensAtSignIn(), SetOpensAtSignIn, out _signIn));
        generalBody.Children.Add(_startupNote.Host);
        _signInError = W.Note("");
        _signInError.Foreground = Ctx.Ink(Palette.Failed);
        _signInError.Visibility = Visibility.Collapsed;
        generalBody.Children.Add(_signInError);
        generalBody.Children.Add(W.Note(Loc.T("At sign-in BambuMaster starts in the notification area only. Open it from the Start menu or the tray icon to see this window.")));

        var language = W.Group(Loc.T("Language"), "", out var languageBody);
        _language = new Dropdown(Loc.T("Language"), Ctx.Theme, LanguageEntries);
        languageBody.Children.Add(W.Row(Loc.T("Language"), _language));
        languageBody.Children.Add(_languageNote.Host);

        var appearance = AppearanceGroup();

        var camera = W.Group(Loc.T("Camera"), Icons.Camera, out var cameraBody);
        cameraBody.Children.Add(W.Switch(Loc.T("Show the printer camera"), Store.CameraEnabled, on => { Store.CameraEnabled = on; Refresh(); }));
        cameraBody.Children.Add(W.Note(Loc.T("Turn the camera on for each printer too, in the printer's settings on its Printer page. While it's off, the camera is hidden everywhere: the Printer page, the tray panel and the menus.")));
        cameraBody.Children.Add(_cameraMore.Host);

        var controls = W.Group(Loc.T("Controls"), "\uE7C9", out var controlsBody);
        controlsBody.Children.Add(W.Switch(Loc.T("Ask before stopping a print"), Store.ConfirmStop, on => Store.ConfirmStop = on));
        controlsBody.Children.Add(W.Note(Loc.T("Pause, stop and speed changes need **LAN Only** mode with **Developer Mode** on the printer (Settings → Network on its screen). Reading status and the chamber light work in any mode.")));

        var bottom = W.Side((camera, 1), (controls, 1));
        bottom.Margin = new Thickness(0, W.Gap, 0, 0);
        return W.Rows((W.Side((general, 1), (language, 1), (appearance, 1)), W.Star), (bottom, W.Star));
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

        _mode.Text = AppTheme.Mode.Title();
        var cameraOn = Store.CameraEnabled;
        _cameraMore.Show(cameraOn.ToString(), () => cameraOn
            ? new Stack
            {
                Spacing = 14,
                Children =
                {
                    W.Switch(Loc.T("Keep the camera connected during prints"), Store.CameraStaysOnWhilePrinting, on => Store.CameraStaysOnWhilePrinting = on),
                    W.Note(Loc.T("The picture shows at once when you open it, but the stream runs for the whole print and uses one of the printer's few camera connections, so Bambu Handy or Bambu Studio may not get the camera meanwhile.")),
                },
            }
            : null);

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

    // MARK: Appearance

    /// <summary>The mode. A change re-themes the panel and this window at once (AppTheme.Changed), this page included.</summary>
    private AccessibleGroup AppearanceGroup()
    {
        var group = W.Group(Loc.T("Appearance"), Icons.ColorPalette, out var body);
        _mode = new Dropdown(Loc.T("Mode"), Ctx.Theme, () => Enum.GetValues<AppearanceMode>()
            .Select(mode => new MenuEntry(mode.Title(), () => { AppTheme.Mode = mode; Refresh(); }, mode == AppTheme.Mode)).ToList());
        body.Children.Add(W.Row(Loc.T("Mode"), _mode));
        return group;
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
