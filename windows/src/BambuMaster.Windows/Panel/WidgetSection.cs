using System.Windows;
using BambuMaster.Core.App;
using BambuMaster.Core.Model;
using BambuMaster.Core.Widgets;
using BambuMaster.Theme;
using BambuMaster.Widgets;

namespace BambuMaster.TrayPanel;

/// <summary>The printer as the Large desktop widget shows it, drawn by the same code: name, job and state in one row, the
/// progress, the temperatures and every AMS unit.</summary>
internal sealed class WidgetSection(PanelContext ctx) : PanelSection(ctx)
{
    private readonly WidgetCard _card = WidgetCard.ForPanel();

    public override FrameworkElement Root => _card;

    /// <summary>The panel shows one connected printer, whose name is in this section: it needs no header.</summary>
    public static bool ReplacesHeader(PrinterStore store) => Online(store) && !store.HasMultiplePrinters;

    public static bool Online(PrinterStore store) => store is { IsConfigured: true, Current: { Status: not null, IsOnline: true } };

    /// <summary>The widget has room for four AMS units; other setups get the filament list.</summary>
    public static bool ShowsFilament(PrinterStatus s) => s.Ams.Count is >= 1 and <= 4 && s.Ams.Sum(u => u.Spools.Count) <= 16;

    protected override void Fill()
    {
        var now = DateTimeOffset.Now;
        var session = Store.Current!;
        var state = WidgetStateWriter.Build(Store.Snapshot(session), now, artFolder: null, motion: false);
        if (!Ctx.Setting(AppSettings.Keys.PanelTemperatures, true)) state = state with { Temps = [] };
        else if (!Ctx.Setting(AppSettings.Keys.PanelChamber, true)) state = state with { Temps = [.. state.Temps.Where(t => t.Kind != "chamber")] };
        if (!Ctx.Setting(AppSettings.Keys.PanelFilament, true) || !ShowsFilament(session.Status!)) state = state with { Units = [] };
        _card.Show(state, null, now);
        Ui.Tip(_card, PanelText.LinkLine(Store));
    }
}
