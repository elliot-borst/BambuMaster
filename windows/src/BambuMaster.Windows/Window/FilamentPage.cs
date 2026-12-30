using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using BambuMaster.Core;
using BambuMaster.Core.Model;
using BambuMaster.Theme;

namespace BambuMaster.AppWindow;

/// <summary>Every loaded spool, large, with its colour, type, what's left and the AMS climate, all on one screen: the AMS units two
/// across, in the order of the widget. Units are rebuilt only when something about their spools changes.</summary>
internal sealed class FilamentPage(WindowContext ctx) : Page(ctx)
{
    private TextBlock _subtitle = null!;
    private readonly Region _body = new();
    private readonly Region _external = new();

    public override FrameworkElement Build()
    {
        _subtitle = W.Subtitle("");
        var root = Rows(GridLength.Auto, new GridLength(1, GridUnitType.Star));
        root.Children.Add(Ui.At(W.PageHeader(Ui.Text(Loc.T("Filament"), WRamp.PageTitle, FontWeights.SemiBold, display: true), _subtitle, _external.Host), 0, 0));
        _body.Host.Margin = new Thickness(0, 16, 0, 0);
        root.Children.Add(Ui.At(_body.Host, 0, 1));
        return root;
    }

    public override bool FillsWindow => true;

    private static Grid Rows(params GridLength[] heights)
    {
        var grid = new Grid();
        foreach (var height in heights) grid.RowDefinitions.Add(new RowDefinition { Height = height });
        return grid;
    }

    public override void Refresh()
    {
        var session = Store.Current;
        var s = session?.Status;
        _subtitle.Text = Subtitle(s);
        if (session is null || s is null || !session.IsOnline)
        {
            var configured = Store.IsConfigured;
            _external.Hide();
            _body.Show($"empty|{configured}", () => W.Empty("",
                configured ? Loc.T("Printer offline") : Loc.T("No printer set up"),
                configured ? Loc.T("Filament appears once BambuMaster is connected.") : Loc.T("Set up your printer on the Printer page.")));
            return;
        }
        var activeId = s.State.IsActive() ? s.ActiveSpoolId : null;
        var ams = PrinterConfig.Ordered(s.Ams, session.Config.AmsOrder);
        var key = session.Id + "|" + string.Join("#", ams.Select(u => $"{u.Id}{u.Kind}{u.Humidity}{u.HumidityLevel}{u.Temperature:0}{u.DryingMinutesLeft}|"
            + string.Join(",", u.Spools.Select(SpoolKey)))) + $"|{(s.ExternalSpool is { } e ? SpoolKey(e) : "")}|{activeId}|{Loc.Language}";
        // Beside the title when there are AMS units, so it doesn't take a row from them; on its own it's the page.
        _external.Show(key, () => ams.Count > 0 && s.ExternalSpool is { } ext ? External(ext, ext.Id == activeId) : null);
        _body.Show(key, () => Units(ams, ams.Count > 0 ? null : s.ExternalSpool, activeId));
    }

    private static string SpoolKey(Spool s) => $"{s.Id}:{s.Color}:{string.Join('-', s.Colors)}:{s.Remain}:{s.Material}:{s.Name}:{s.IsLoaded}:{s.Weight}:{s.Brand}";

    /// <summary>"4 spools loaded · 2400g of filament on hand", or what it's printing with.</summary>
    private static string Subtitle(PrinterStatus? s)
    {
        if (s is null) return Loc.T("Spools in your AMS and on the external holder");
        var spools = s.AllSpools.ToList();
        var loaded = spools.Count(sp => sp.IsLoaded);
        var grams = spools.Select(sp => sp.GramsLeft).OfType<int>().ToList();
        var count = Loc.P("%lld spool(s) loaded", loaded);
        var active = s.State.IsActive() ? s.ActiveSpool : null;
        if (grams.Count > 0 && active is null) return count + " · " + Loc.F("%@ of filament on hand", Format.Grams(grams.Sum()));
        if (active is not null) return count + " · " + Loc.F("printing with %@ %@", active.SlotName, active.DisplayName);
        return count;
    }

    /// <summary>The external holder in one line: the spool, its colour and type, or that it's empty.</summary>
    private FrameworkElement External(Spool spool, bool active)
    {
        var title = Ui.Text(Loc.T("External spool"), WRamp.Body, FontWeights.SemiBold, ThemeKeys.TextSecondary);
        var name = Ui.Text(spool.IsLoaded ? spool.ColorName ?? spool.DisplayName : Loc.T("Empty slot"), WRamp.Body, FontWeights.SemiBold,
            spool.IsLoaded ? ThemeKeys.TextPrimary : ThemeKeys.TextSecondary);
        if (active) name.Foreground = Ctx.Ink(Palette.Accent);
        var row = new Stack { Orientation = Orientation.Horizontal, Spacing = 10, Children = { title, new SpoolSwatch(spool, 24), name } };
        if (spool.IsLoaded) row.Children.Add(Ui.Text(Detail(spool), WRamp.Body, null, ThemeKeys.TextSecondary));
        var card = new AccessibleCard { Child = row, CornerRadius = Metrics.Card, Padding = new Thickness(14, 8, 14, 8), BorderThickness = new Thickness(1) };
        Ui.Tint(card, null);
        var help = Help(spool);
        Ui.Tip(card, help);
        AutomationProperties.SetName(card, help.Replace('\n', ','));
        return card;
    }

    private const double UnitGap = 28, SlotGap = 12;

    /// <summary>As high as a unit's cards get; with one or two units they'd fill the whole screen.</summary>
    private const double MaxUnitHeight = 440;

    private UIElement Units(List<AmsUnit> ams, Spool? external, int? activeId)
    {
        if (ams.Count == 0 && external is null)
            return W.Empty("\uEA3A", Loc.T("No AMS connected"), Loc.T("Spools loaded in an AMS or on the external holder appear here."));
        var units = ams.ConvertAll(u => Unit(u.Title, Climate(u), u.Spools, activeId));
        if (external is not null) units.Add(Unit(Loc.T("External spool"), null, [external], activeId));
        var columns = units.Count == 1 ? 1 : 2;
        // A rack has more than one row of slots.
        var slotRows = (Math.Max(4, ams.Select(u => u.Spools.Count).DefaultIfEmpty(0).Max()) + 3) / 4;
        // Every row carries the gap below it, so their cards are equally tall; the grid takes the last one back.
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Stretch, Margin = new Thickness(0, 0, 0, -UnitGap) };
        for (var c = 0; c < columns; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < units.Count; i++)
        {
            if (i % columns == 0) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MaxHeight = MaxUnitHeight * slotRows + UnitGap });
            units[i].Margin = new Thickness(i % columns == 0 ? 0 : UnitGap / 2, 0, i % columns == columns - 1 ? 0 : UnitGap / 2, UnitGap);
            grid.Children.Add(Ui.At(units[i], i % columns, i / columns));
        }
        return grid;
    }

    /// <summary>A unit's title and climate over its slots, four across.</summary>
    private Grid Unit(string name, UIElement? climate, List<Spool> spools, int? activeId)
    {
        var header = Ui.Columns("*", "Auto");
        var title = Ui.Text(name, 18, FontWeights.SemiBold);
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
        header.Children.Add(Ui.At(title, 0));
        if (climate is not null) header.Children.Add(Ui.At(climate, 1));
        var slots = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(-SlotGap / 2, 12 - SlotGap / 2, -SlotGap / 2, -SlotGap / 2) };
        foreach (var spool in spools)
        {
            var card = SpoolCard(spool, spool.Id == activeId);
            card.Margin = new Thickness(SlotGap / 2);
            slots.Children.Add(card);
        }
        var unit = Rows(GridLength.Auto, new GridLength(1, GridUnitType.Star));
        unit.Children.Add(Ui.At(header, 0, 0));
        unit.Children.Add(Ui.At(slots, 0, 1));
        return unit;
    }

    /// <summary>Humidity (amber when it's high), drying (orange with the time left while it's on) and temperature.</summary>
    private StackPanel Climate(AmsUnit unit)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        void Add(Icons.Vector icon, string text, Color? tint)
        {
            var label = Ui.Tabular(Ui.Text(text, WRamp.Body, FontWeights.SemiBold, ThemeKeys.TextSecondary));
            if (tint is { } t) label.Foreground = Ctx.Ink(t);
            label.Margin = new Thickness(5, 0, 0, 0);
            var glyph = Icons.Draw(icon, 14, tint is { } c ? Ctx.Ink(c) : Ctx.Brush(ThemeKeys.TextSecondary));
            row.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 0, 0), Children = { glyph, label } });
        }
        if (unit.Humidity is { } h) Add(Icons.Vector.Drop, Loc.F("%lld%% humidity", h), h > 40 ? Palette.Paused : null);
        else if (unit.HumidityLevel is { } level) Add(Icons.Vector.Drop, Loc.F("Humidity %lld of 5", level), level >= 4 ? Palette.Paused : null);
        if (unit.DryingMinutesLeft > 0) Add(Icons.Vector.Sun, Loc.F("Drying · %@ left", Format.Duration(unit.DryingMinutesLeft)), Palette.Bed);
        // "Drying" is the widget's own word, not in the catalog. The first AMS and the Lite can't dry.
        else if (unit.Kind is not (AmsKind.Ams or AmsKind.Lite)) Add(Icons.Vector.Sun, "Drying " + Loc.T("Off"), null);
        if (unit.Temperature is { } temperature) Add(Icons.Vector.Thermometer, Format.Temperature(temperature), null);
        return row;
    }

    /// <summary>One slot: the spool and its slot label, the colour's name over the type as on the widget, and at the
    /// bottom what's left.</summary>
    private FrameworkElement SpoolCard(Spool spool, bool active)
    {
        var label = new Border
        {
            CornerRadius = Metrics.Pill, Padding = new Thickness(8, 2, 8, 3), HorizontalAlignment = HorizontalAlignment.Right,
            Child = Ui.Text(spool.Label, WRamp.Detail, FontWeights.Bold, display: true),
        };
        Ui.Capsule(label);
        label.SetResourceReference(Border.BackgroundProperty, ThemeKeys.Track);
        var badges = new Stack { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Children = { label } };
        if (active)
        {
            var inUse = Ui.Text(Loc.T("In use"), Ramp.Caption, FontWeights.SemiBold);
            inUse.Foreground = Ctx.Ink(Palette.Accent);
            inUse.HorizontalAlignment = HorizontalAlignment.Right;
            badges.Children.Add(inUse);
        }
        var top = Ui.Columns("Auto", "*");
        top.Children.Add(Ui.At(new SpoolSwatch(spool, 88), 0));
        top.Children.Add(Ui.At(badges, 1));

        var first = Ui.Text(!spool.IsLoaded ? Loc.T("Empty slot") : spool.ColorName ?? spool.DisplayName, 17, FontWeights.SemiBold,
            spool.IsLoaded ? ThemeKeys.TextPrimary : ThemeKeys.TextSecondary);
        var names = new Stack { Spacing = 2, Children = { first, Ui.Text(spool.IsLoaded ? Detail(spool) : Loc.T("Load a spool to see it here"), WRamp.Body, null, ThemeKeys.TextSecondary) } };

        var measured = spool.IsLoaded && spool.Remain is not null;
        var amounts = Ui.Columns("*", "Auto");
        amounts.Children.Add(Ui.At(Ui.Tabular(Ui.Text(!spool.IsLoaded ? "" : spool.GramsLeft is { } grams ? Format.Grams(grams) : measured ? $"{spool.Remain}%" : "—", 22, FontWeights.SemiBold)), 0));
        if (measured && spool.GramsLeft is not null)
        {
            var percent = Ui.Tabular(Ui.Text($"{spool.Remain}%", WRamp.Body, FontWeights.SemiBold, ThemeKeys.TextSecondary));
            percent.VerticalAlignment = VerticalAlignment.Bottom;
            percent.Margin = new Thickness(0, 0, 0, 3);
            amounts.Children.Add(Ui.At(percent, 1));
        }
        var tint = Palette.FromBambu(spool.Color) is { } c && Palette.Luminance(spool.Color) <= 0.88 ? Color.FromRgb(c.R, c.G, c.B) : Palette.Idle;
        // Every card keeps the same proportions, measured or not.
        var bar = new ProgressCapsule(8) { Tint = tint, Opacity = measured ? 1 : 0 };
        bar.SetProgress((spool.Remain ?? 0) / 100.0, false);

        var content = Rows(GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto);
        names.VerticalAlignment = VerticalAlignment.Center;
        names.Margin = new Thickness(0, 12, 0, 12);
        content.Children.Add(Ui.At(top, 0, 0));
        content.Children.Add(Ui.At(names, 0, 1));
        content.Children.Add(Ui.At(new Stack { Spacing = 8, Children = { amounts, bar } }, 0, 2));
        var card = new AccessibleCard { Child = content, CornerRadius = Metrics.Card, Padding = new Thickness(16), BorderThickness = new Thickness(active ? 1.2 : 1) };
        Ui.Tint(card, active ? Palette.Accent : null);
        if (active) card.BorderBrush = Palette.Brush(Palette.WithAlpha(Palette.Accent, 0.6));
        var help = Help(spool);
        Ui.Tip(card, help);
        AutomationProperties.SetName(card, help.Replace('\n', ',') + (measured ? $", {spool.Remain}%" : ""));
        return card;
    }

    /// <summary>"PLA Matte", with the material when the name doesn't say it, and the hex code when the colour has no name
    /// (the name is on the first line then).</summary>
    private static string Detail(Spool spool)
    {
        var parts = new List<string>();
        if (spool.ColorName is not null) parts.Add(spool.DisplayName);
        else if (spool.Brand is { } brand) parts.Add(brand);
        if (!string.IsNullOrEmpty(spool.Material) && !spool.DisplayName.Contains(spool.Material, StringComparison.CurrentCultureIgnoreCase)) parts.Add(spool.Material);
        if (spool.ColorName is null) parts.Add("#" + Hex(spool.Color));
        return string.Join(" · ", parts);
    }

    private static string Hex(string color) => color.Length >= 6 ? color[..6] : color;

    private static string Help(Spool spool)
    {
        if (!spool.IsLoaded) return Loc.F("%@: empty", spool.SlotName);
        var lines = new List<string>
        {
            string.Join(" ", new[] { spool.Brand, spool.DisplayName }.Where(p => !string.IsNullOrEmpty(p))),
            string.Join(" · ", new[] { spool.ColorName, "#" + Hex(spool.Color) }.Where(p => !string.IsNullOrEmpty(p))),
        };
        if (spool.NozzleRange is { } range) lines.Add(Loc.F("Prints at %lld–%lld °C", range.Low, range.High));
        if (spool.Remain is null)
            lines.Add(spool.IsExternal ? Loc.T("The external holder can’t weigh the spool.") : Loc.T("Only Bambu Lab spools with an RFID tag report what’s left."));
        return string.Join("\n", lines);
    }
}
