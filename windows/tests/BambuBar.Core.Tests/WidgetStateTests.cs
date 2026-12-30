using System.Text.Json;
using BambuBar.Core.App;
using BambuBar.Core.Json;
using BambuBar.Core.Model;
using BambuBar.Core.Protocol;
using BambuBar.Core.Widgets;

namespace BambuBar.Core.Tests;

/// <summary>The widgets' state file (contract v1): the Mac's WidgetState rules, per state.</summary>
public sealed class WidgetStateTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bambubar-widgets-" + Guid.NewGuid());
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 13, 30, 0, TimeSpan.Zero);

    public void Dispose()
    {
        try { Directory.Delete(_folder, true); } catch (DirectoryNotFoundException) { }
    }

    private static PrinterSnapshot Snap(PrinterStatus? status, PrinterSnapshot.LinkState link = PrinterSnapshot.LinkState.Online,
        JobRecord? last = null) => new()
    {
        Serial = "22E00A000000000", PrinterName = "P2S Workshop", Model = "P2S", Link = link, Status = status, LastJob = last,
        SavedAt = Now,
    };

    private static PrinterStatus Sample(Action<PrinterStatus>? change = null)
    {
        var s = DemoDriver.Sample();
        s.UpdatedAt = Now;
        change?.Invoke(s);
        return s;
    }

    [Fact]
    public void Printing()
    {
        var w = WidgetStateWriter.Build(Snap(Sample()), Now);
        Assert.Equal("printing", w.State);
        Assert.Equal("Printing", w.Caption);
        Assert.Equal("Rear Dry Pod", w.Headline);
        Assert.Equal("1h 02m left", w.StateLine);
        Assert.StartsWith("Done ", w.Detail);
        Assert.EndsWith(" · 170/305", w.Detail);
        Assert.Equal(64, w.Progress);
        Assert.Equal(Now.AddMinutes(62).ToUnixTimeSeconds(), w.EndsAt);
        // The active spool is Gold (F4A925): dark enough for the bar.
        Assert.Equal("#F4A925", w.Tint);
        Assert.Equal(["Nozzle", "Bed", "Chamber"], w.Temps.Select(t => t.Label));
        Assert.Equal("220°", w.Temps[0].Value);
        Assert.Equal("AMS 2 Pro A", w.Ams?.Title);
        Assert.Equal("16%", w.Ams?.Humidity);
        Assert.Equal(4, w.Spools.Count);
        Assert.True(w.Spools[3].Active);
        Assert.Equal("PLA Silk+ · A4", w.ActiveSpoolLine);
        Assert.Equal("{0}h {1}m", w.Strings.HoursMinutes);
        Assert.Equal("{0} left", w.Strings.Left);
        Assert.Equal("left", w.Strings.LeftWord);
        Assert.Equal("Last: {0}", w.Strings.Last);
        Assert.Equal("bambubar://printer/22E00A000000000", w.Url);
        Assert.NotNull(w.Finish);
        Assert.Equal("Offline", w.Offline.Caption);
        Assert.Null(w.Info);
    }

    [Fact]
    public void PausedLeadsWithTheReason()
    {
        var w = WidgetStateWriter.Build(Snap(Sample(s => { s.State = JobState.Paused; s.StageId = 6; })), Now);
        Assert.Equal("Filament ran out", w.Reason);
        Assert.Equal("Paused: filament ran out", w.StateLine);
        Assert.Equal("Layer 170/305 · 64%", w.Detail);
        Assert.Equal(WidgetPalette.Paused, w.Tint);
    }

    [Fact]
    public void CanceledIsGreyNotRed()
    {
        var w = WidgetStateWriter.Build(Snap(Sample(s => { s.State = JobState.Failed; s.Canceled = true; })), Now);
        Assert.Equal("Canceled", w.Caption);
        Assert.Equal(WidgetPalette.Idle, w.StateColor);
        Assert.Equal(WidgetPalette.Secondary, w.Tint);
    }

    [Fact]
    public void IdleShowsTheLastJob()
    {
        var last = new JobRecord { Name = "Benchy", StartedAt = Now.AddHours(-2), EndedAt = Now.AddMinutes(-65), Outcome = JobOutcome.Finished };
        var w = WidgetStateWriter.Build(Snap(Sample(s => { s.State = JobState.Idle; s.JobName = ""; }), last: last), Now);
        Assert.Equal("Ready", w.Headline);
        Assert.Equal("Last: Benchy", w.StateLine);
        Assert.Equal("1h 05m ago", w.LastJob?.Ago);
        Assert.Equal("took 55m", w.LastJob?.Took);
    }

    [Theory]
    [InlineData(PrinterSnapshot.LinkState.Offline, "Offline", "Offline", "Waiting for the printer")]
    [InlineData(PrinterSnapshot.LinkState.Unauthorized, "Access code rejected", "Access code rejected", "Enter the access code again in the app")]
    [InlineData(PrinterSnapshot.LinkState.Unconfigured, "Set up BambuMaster", "Set up BambuMaster", "Open the app to connect your printer")]
    [InlineData(PrinterSnapshot.LinkState.Connecting, "Connecting…", "Connecting…", "Waiting for the printer")]
    public void NotLive(PrinterSnapshot.LinkState link, string caption, string headline, string line)
    {
        // The last status is kept but not shown while the printer isn't answering.
        var w = WidgetStateWriter.Build(Snap(link == PrinterSnapshot.LinkState.Connecting ? null : Sample(), link), Now);
        Assert.False(w.Live);
        Assert.Equal(caption, w.Caption);
        Assert.Equal(headline, w.Headline);
        Assert.Equal(line, w.StateLine);
        Assert.Empty(w.Temps);
        Assert.NotNull(w.Info);
        Assert.NotEqual("", w.Detail);
        if (link == PrinterSnapshot.LinkState.Unauthorized) Assert.Equal(WidgetPalette.Paused, w.StateColor);
        if (link == PrinterSnapshot.LinkState.Unconfigured) Assert.Equal("Open the app", w.Detail);
    }

    [Fact]
    public void WriterWritesEveryPrinterTheDefaultAndArt()
    {
        var writer = new WidgetStateWriter(_folder);
        var reloads = 0;
        writer.Reload = () => reloads++;
        var fleet = new FleetSnapshot { Printers = [Snap(Sample())], MenuBarSerial = "22E00A000000000", SavedAt = Now };
        writer.Write(fleet, reload: true);
        var state = JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, "22E00A000000000.json"))).RootElement;
        Assert.Equal(1, state.GetProperty("v").GetInt32());
        Assert.Equal("Rear Dry Pod", state.GetProperty("headline").GetString());
        var art = state.GetProperty("art").GetString()!;
        Assert.True(File.Exists(Path.Combine(_folder, art)));
        // Light on: the unlit variant is there for the skin's crossfade, and different.
        var unlit = state.GetProperty("artUnlit").GetString()!;
        Assert.NotEqual(art, unlit);
        Assert.True(File.Exists(Path.Combine(_folder, unlit)));
        Assert.Equal("22E00A000000000", JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, "default.json"))).RootElement.GetProperty("serial").GetString());
        Assert.Equal(1, reloads);
        // A forgotten printer's file goes; the default falls back to "set up".
        writer.Write(new FleetSnapshot { Printers = [], SavedAt = Now }, reload: false);
        Assert.False(File.Exists(Path.Combine(_folder, "22E00A000000000.json")));
        Assert.Equal("unconfigured", JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, "default.json"))).RootElement.GetProperty("link").GetString());
        Assert.Equal(1, reloads);
    }

    [Fact]
    public void EveryAmsUnitIsInTheState()
    {
        var doc = new ReportDocument();
        doc.Apply((Dictionary<string, object?>)PlainJson.Parse(File.ReadAllText(Repo.Shared("ModelReports", "O1C.json")))!);
        var status = ReportParser.Status(doc, HmsCatalog.Shared);
        status.FitTo(PrinterModel.Find("O1C"));
        status.UpdatedAt = Now;
        var snap = new PrinterSnapshot
        {
            Serial = "31BF00000000011", PrinterName = "H2C", Model = "H2C",
            Link = PrinterSnapshot.LinkState.Online, Status = status, SavedAt = Now,
        };
        // Drying: the time left on that unit only.
        foreach (var u in status.Ams) u.DryingMinutesLeft = 0;
        status.Ams[1].DryingMinutesLeft = 200;
        var state = WidgetStateWriter.Build(snap, Now);
        Assert.True(state.Units.Count >= 4);
        Assert.Equal("3h 20m", state.Units[1].Drying);
        Assert.Null(state.Units[0].Drying);
        Assert.Null(state.Ams?.Drying);
        Assert.Equal("Drying 3h 20m", state.Units[1].DryingLine);
        Assert.Equal("Drying Off", state.Units[0].DryingLine);
        Assert.All(status.Ams.Zip(state.Units), p => Assert.Equal(p.First.Title, $"{p.Second.Kind} {p.Second.Name?.Replace("Unit ", "")}".Trim()));
        Assert.All(status.Ams.Zip(state.Units), p => Assert.Equal(p.First.Humidity is { } h ? $"Humidity {h}%" : null, p.Second.HumidityLine));
        Assert.Equal(status.Ams.Select(u => u.Title), state.Units.Select(u => u.Title));
        Assert.All(state.Units.Take(4), u => Assert.Equal(4, u.Spools.Count));
        Assert.Equal(state.Units[0].Spools, state.Spools);
        var slot = status.Ams[3].Spools[1];
        Assert.Equal(slot.IsLoaded ? slot.RemainText : "", state.Units[3].Spools[1].Remain);
        Assert.Equal(slot.IsLoaded ? slot.DisplayName : null, state.Units[3].Spools[1].Type);
        Assert.Equal(slot.IsLoaded ? slot.ColorName : null, state.Units[3].Spools[1].ColorName);
        Assert.Equal("1000g", Format.Grams(1000));
        Assert.Equal(slot.GramsLeft is { } left ? Format.Grams(left) : null, state.Units[3].Spools[1].Grams);
        // Both nozzles, each with its side.
        Assert.Equal(["Left Nozzle", "Right Nozzle"], state.Temps.Where(t => t.Side is not null).Select(t => t.Label).Order());
        Assert.Equal(["left", "right"], state.Temps.Select(t => t.Side).OfType<string>().Order());
        // The order they were dragged into; units it doesn't name follow.
        int[] ids = [.. status.Ams.Select(u => u.Id)];
        var moved = WidgetStateWriter.Build(snap with { AmsOrder = [ids[2], ids[0]] }, Now);
        Assert.Equal([ids[2], ids[0], ids[1], .. ids[3..]], moved.Units.Select(u => u.Id!.Value));
    }

    [Fact]
    public void P3CWidgetStateIncludesAllSevenSpools()
    {
        var json = (Dictionary<string, object?>)PlainJson.Parse(File.ReadAllText(Repo.Shared("ModelReports", "N11.json")))!;
        var doc = new ReportDocument();
        doc.Apply(json);
        var status = ReportParser.Status(doc, HmsCatalog.Shared);
        status.FitTo(PrinterModel.Find("N11"));
        status.UpdatedAt = Now;
        var snap = new PrinterSnapshot
        {
            Serial = "331F00000000016", PrinterName = "P3C SwapTek", Model = "P3C",
            Link = PrinterSnapshot.LinkState.Online, Status = status, SavedAt = Now,
        };
        var state = WidgetStateWriter.Build(snap, Now, _folder);
        Assert.Equal("AMS 3P", state.Ams?.Title);
        Assert.Equal(7, state.Spools.Count);
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7"], state.Spools.Select(s => s.Label));
        Assert.NotNull(state.Art);
        Assert.True(File.Exists(Path.Combine(_folder, state.Art!)));
    }
}

/// <summary>Writes a state file per scene for the skins' development (BAMBUBAR_STATE_OUT=folder).</summary>
public class WidgetStateSamples
{
    [Fact]
    public void WritesSamplesWhenAsked()
    {
        var folder = Environment.GetEnvironmentVariable("BAMBUBAR_STATE_OUT");
        Assert.SkipWhen(folder is null, "Set BAMBUBAR_STATE_OUT to write sample state files");
        Directory.CreateDirectory(folder!);
        // Fixed, so the samples (and the skin tests that read them) don't change with the clock: printing ends 17:15
        // local time, shown the en-US way ("5:15 PM").
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
        var local = new DateTime(2026, 11, 10, 16, 13, 0);
        var now = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
        var last = new JobRecord { Name = "Benchy", StartedAt = now.AddHours(-3), EndedAt = now.AddHours(-2), Outcome = JobOutcome.Finished };
        void Save(string name, PrinterSnapshot snapshot) =>
            File.WriteAllText(Path.Combine(folder!, name + ".json"),
                System.Text.Json.JsonSerializer.Serialize(WidgetStateWriter.Build(snapshot, now, folder, motion: true), WidgetState.Json));
        PrinterSnapshot Snap(string scenario, PrinterSnapshot.LinkState link = PrinterSnapshot.LinkState.Online, string model = "P2S", int variant = 0)
        {
            PrinterStatus? status = null;
            if (Enum.TryParse<DemoDriver.Scenario>(scenario, true, out var s))
            {
                var driver = new DemoDriver(s, variant) { OnStatus = (st, _) => status = st };
                driver.Start(animate: false);
                if (status is not null) status.UpdatedAt = now;
            }
            return new PrinterSnapshot { Serial = "22E00A000000000", PrinterName = "P2S Workshop", Model = model, Link = link,
                Status = status, LastJob = last, SavedAt = now };
        }
        foreach (var scenario in new[] { "printing", "preparing", "paused", "idle" }) Save(scenario, Snap(scenario));
        // A print that just ended is its own last job.
        Save("finished", Snap("finished") with { LastJob = last with { Name = "Rear Dry Pod", StartedAt = now.AddMinutes(-90), EndedAt = now.AddMinutes(-5) } });
        Save("failed", Snap("failed") with { LastJob = last with { Name = "Rear Dry Pod", StartedAt = now.AddMinutes(-60), EndedAt = now.AddMinutes(-5), Outcome = JobOutcome.Failed } });
        Save("a1-multicolour", Snap("printing", model: "A1", variant: 2));
        Save("h2d-two-nozzles", Snap("printing", model: "H2D", variant: 3));
        Save("offline", Snap("printing", PrinterSnapshot.LinkState.Offline));
        Save("connecting", Snap("none", PrinterSnapshot.LinkState.Connecting));
        Save("unauthorized", Snap("none", PrinterSnapshot.LinkState.Unauthorized));
        Save("unconfigured", PrinterSnapshot.Unconfigured(now));
    }
}
