using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BambuMaster.Core;
using BambuMaster.Core.App;
using BambuMaster.Core.Model;
using BambuMaster.Theme;
using BambuMaster.TrayPanel;

namespace BambuMaster.AppWindow;

/// <summary>
/// The window's main page, all of it on one screen: the job with the print controls, the issues and the camera; temperatures,
/// fans and what the printer has and is; the filament; and the printer's settings (its name included). Offline, the
/// connection card beside the settings. The job card, tiles, filament, controls and connection card are the panel's own
/// sections, some drawn larger.
/// </summary>
internal sealed class PrinterPage(WindowContext ctx) : Page(ctx)
{
    /// <summary>How much larger than in the panel the job and connection cards are.</summary>
    private const double HeroScale = 1.75;

    private static readonly double[] OnlineShares = [1.9, 1, 1.2, 1], OfflineShares = [1.9, 0, 0, 1];

    private Grid _columns = null!;
    private FrameworkElement _state = null!, _filamentCard = null!;
    private RefreshControl _refresh = null!;
    private Border _hero = null!;
    private JobSection _job = null!;
    private ControlsSection _controls = null!;
    private Border _controlsHost = null!;
    private FrameworkElement _lockedNote = null!;
    private readonly Region _issues = new();
    private readonly Region _camera = new();
    private TemperatureSection _temperatures = null!;
    private readonly Region _fans = new();
    private FilamentSection _filament = null!;
    private readonly Region _machine = new();
    private ConnectionSection _connection = null!;
    private Border _connectionHost = null!;
    private PrinterSettingsGroup? _settings;
    private PanelContext _panel = null!;

    public override FrameworkElement Build()
    {
        // The page's tiles always show the chamber, whatever the panel's switch says (the TemperatureTiles here
        // ignore it), so the sections get settings of their own with the defaults.
        var p = Ctx.Panel;
        _panel = new PanelContext
        {
            Store = p.Store, Settings = new AppSettings(null), Theme = p.Theme, Dark = p.Dark, Animate = p.Animate,
            Navigate = p.Navigate, Quit = p.Quit, ShowsAll = p.ShowsAll, SetShowsAll = p.SetShowsAll,
        };
        _refresh = new RefreshControl(Ctx);

        _job = new JobSection(_panel, HeroScale);
        _hero = Below(new Border { Child = _job.Root, LayoutTransform = new ScaleTransform(HeroScale, HeroScale) });
        _connection = new ConnectionSection(_panel);
        _connectionHost = new Border { Child = _connection.Root, LayoutTransform = new ScaleTransform(HeroScale, HeroScale) };

        _controls = new ControlsSection(_panel);
        _controlsHost = Below(_controls.Root);
        var lockIcon = Icons.Glyph(Icons.Lock, 12);
        lockIcon.VerticalAlignment = VerticalAlignment.Top;
        lockIcon.Margin = new Thickness(0, 2, 8, 0);
        var note = W.Note(Loc.T("The printer only accepts pause, stop and speed changes from apps in **LAN Only** mode with **Developer Mode** on (printer screen → Settings → Network). Status and the chamber light work either way."));
        var locked = Ui.Columns("Auto", "*");
        locked.Children.Add(Ui.At(lockIcon, 0));
        locked.Children.Add(Ui.At(note, 1));
        _lockedNote = Below(locked);

        _temperatures = new TemperatureSection(_panel, perRow: 2);
        _fans.Host.Margin = new Thickness(0, Metrics.Gap, 0, 0);
        var climate = W.Group(Loc.T("Temperatures"), Icons.Draw(Icons.Vector.Thermometer, 16, Ctx.Brush(ThemeKeys.TextLink)),
            new StackPanel { Children = { _temperatures.Root, _fans.Host } });
        climate.Margin = new Thickness(0, 0, 0, W.Gap);

        _filament = new FilamentSection(_panel, swatch: 48, spacing: 20);
        _filamentCard = W.Group(Loc.T("Filament"), AppPage.Filament.Glyph(), _filament.Root);

        var job = W.Rows((_hero, GridLength.Auto), (_connectionHost, GridLength.Auto), (_controlsHost, GridLength.Auto), (_lockedNote, GridLength.Auto),
            (_issues.Host, GridLength.Auto), (_camera.Host, W.Star));
        _state = W.Rows((climate, GridLength.Auto), (_machine.Host, W.Star));
        // The page is built again for another printer.
        FrameworkElement settings = new Border();
        if (Store.Current is { } current)
        {
            _settings = new PrinterSettingsGroup(Ctx, current);
            settings = _settings.Root;
        }
        return _columns = W.Side((job, OnlineShares[0]), (_state, OnlineShares[1]), (_filamentCard, OnlineShares[2]), (settings, OnlineShares[3]));

        static Border Below(FrameworkElement content) => new() { Child = content, Margin = new Thickness(0, 0, 0, W.Gap) };
    }

    public override void Refresh()
    {
        var session = Store.Current;
        var status = session?.Status;
        var online = session is not null && status is not null && session.IsOnline;
        _refresh.Update();
        var shares = online ? OnlineShares : OfflineShares;
        for (var i = 0; i < shares.Length; i++) _columns.ColumnDefinitions[i].Width = new GridLength(shares[i], GridUnitType.Star);
        _state.Visibility = _filamentCard.Visibility = online ? Visibility.Visible : Visibility.Collapsed;

        _hero.Visibility = online ? Visibility.Visible : Visibility.Collapsed;
        _job.Update(online);
        var controls = online && Store.ShowPrinterActions && status!.State.IsActive();
        _controlsHost.Visibility = controls ? Visibility.Visible : Visibility.Collapsed;
        _controls.Update(controls);
        _lockedNote.Visibility = controls && status!.ControlsLocked ? Visibility.Visible : Visibility.Collapsed;

        if (online)
        {
            var issues = status!.Issues;
            _issues.Show(string.Join("#", issues.Select(i => i.Id)) + "|" + session!.Id, () =>
            {
                if (issues.Count == 0) return null;
                var list = new Stack { Spacing = 10, Margin = new Thickness(0, 0, 0, W.Gap) };
                foreach (var issue in issues)
                {
                    var serial = session!.Id;
                    list.Children.Add(new IssueBanner(Ctx, issue, () => Store.Current?.Dismiss(issue), () => Store.Ignore(issue, serial)));
                }
                return list;
            });
            _camera.Show($"{session.ShowsCamera}|{Store.CameraEnabled}|{Ctx.Settings.Get(WindowSettings.CameraOnPrinterPage, true)}|{session.Id}", () => CameraCard.Build(Ctx, session, Refresh));
            _fans.Show(FanTile.Key(status), () => FanTile.Build(Ctx, status));
            _machine.Show(MachineKey(session), () => Machine(session));
        }
        else
        {
            _issues.Hide();
            _camera.Hide();
            _fans.Hide();
            _machine.Hide();
        }
        _temperatures.Update(online);
        _filament.Update(online && (status!.Ams.Count > 0 || status.ExternalSpool is { IsLoaded: true }));
        _connectionHost.Visibility = session is not null && !online ? Visibility.Visible : Visibility.Collapsed;
        _connection.Update(session is not null && !online);
        _settings?.Refresh();
    }

    // MARK: Printer details

    private static string MachineKey(PrinterSession session)
    {
        var s = session.Status!;
        return string.Join("|", session.Id, session.Speed, s.NozzleDiameter, s.NozzleType, s.DoorOpen, s.ChamberLightOn is null, session.ChamberLightOn,
            s.WifiSignal, s.HasSdCard, s.LiveViewEnabled, s.Firmware, s.UpdateAvailable, Loc.Language);
    }

    /// <summary>How the printer is set now, then what this model is built for, from Bambu Lab's published profiles.</summary>
    private AccessibleGroup Machine(PrinterSession session)
    {
        var s = session.Status!;
        const string dash = "—";
        var rows = new Stack { Spacing = 9 };
        rows.Children.Add(W.DetailRow(Loc.T("Speed"), Loc.F("%@ (%lld%%)", session.Speed.Title(), session.Speed.Percent()), Icons.Speed(session.Speed, 13, Ctx.Brush(ThemeKeys.TextSecondary))));
        rows.Children.Add(W.DetailRow(Loc.T("Nozzle"), NozzleText(s), W.Vector(Icons.Vector.Flame, Ctx)));
        if (s.DoorOpen is { } open)
            rows.Children.Add(W.DetailRow(Loc.T("Door"), open ? Loc.T("Open", "Door") : Loc.T("Closed", "Door"), W.Glyph("\uE8B7")));
        if (s.ChamberLightOn is not null)
            rows.Children.Add(W.DetailRow(Loc.T("Light"), session.ChamberLightOn ? Loc.T("On") : Loc.T("Off"), W.Vector(Icons.Vector.Bulb, Ctx)));
        rows.Children.Add(W.DetailRow(Loc.T("Network"), s.WifiSignal is { } dbm ? $"{PanelText.WiFi(dbm)} ({dbm} dBm)" : dash, W.Glyph("\uE701")));
        var storage = session.Config.Model?.Storage;
        rows.Children.Add(W.DetailRow(Loc.T("Storage"), storage.Describe(s.HasSdCard), W.Glyph(storage switch { StorageMedia.UsbDrive => "\ue88e", StorageMedia.SdCard => "\ue7f1", _ => "\ueda2" })));
        rows.Children.Add(W.DetailRow(Loc.T("Live View"), s.LiveViewEnabled switch { true => Loc.T("On"), false => Loc.T("Off"), _ => dash }, W.Glyph(Icons.Camera)));
        rows.Children.Add(W.DetailRow(Loc.T("Firmware"), (s.Firmware ?? dash) + (s.UpdateAvailable ? " · " + Loc.T("Update available") : ""), W.Glyph("\uE770")));
        if (session.Config.Model is { } model)
        {
            rows.Children.Add(W.Divider());
            rows.Children.Add(W.DetailRow(Loc.T("Build volume"), model.BuildVolumeText, W.Glyph("\uF158")));
            rows.Children.Add(W.DetailRow(Loc.T("Chamber"), model.ChamberText, W.Vector(Icons.Vector.Thermometer, Ctx)));
            rows.Children.Add(W.DetailRow(Loc.T("Nozzles"), model.NozzleCount == 2 ? Loc.F("Two, up to %lld °C", model.NozzleMax) : Loc.F("One, up to %lld °C", model.NozzleMax), W.Vector(Icons.Vector.Flame, Ctx)));
            rows.Children.Add(W.DetailRow(Loc.T("Bed"), Loc.F("Up to %lld °C", model.BedMax), W.Vector(Icons.Vector.HeatWaves, Ctx)));
        }
        return W.Group(Loc.T("Printer"), Icons.Printer, rows, trailing: Detached(_refresh));
    }

    /// <summary>The refresh control outlives the card it sits in, which is built again with every change.</summary>
    private static RefreshControl Detached(RefreshControl control)
    {
        if (control.Parent is Grid old) old.Children.Remove(control);
        return control;
    }

    private static string NozzleText(PrinterStatus s)
    {
        var parts = new List<string>();
        if (s.NozzleDiameter is { } d) parts.Add(d.ToString("0.0", CultureInfo.CurrentCulture) + " mm");
        if (s.NozzleType is { } t) parts.Add(NozzleType(t));
        return parts.Count == 0 ? "—" : string.Join(" · ", parts);
    }

    /// <summary>"HS01" → "Hardened steel", "HH01" → "Hardened steel, high flow".</summary>
    public static string NozzleType(string code)
    {
        var upper = code.ToUpperInvariant();
        if (upper.Length < 4)
            return upper.Contains("HARDENED") ? Loc.T("Hardened steel") : upper.Contains("STAINLESS") ? Loc.T("Stainless steel") : code;
        var material = upper[2..4] switch
        {
            "00" => Loc.T("Stainless steel"),
            "01" => Loc.T("Hardened steel"),
            "05" => Loc.T("Tungsten carbide"),
            _ => code,
        };
        return upper[1] switch
        {
            'U' => Loc.F("%@, TPU high flow", material),
            'H' or 'E' => Loc.F("%@, high flow", material),
            _ => material,
        };
    }

    public override void Dispose()
    {
        _refresh.Dispose();
        _issues.Hide();
    }
}
