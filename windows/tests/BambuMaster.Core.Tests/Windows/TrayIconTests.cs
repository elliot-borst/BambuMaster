using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BambuMaster.Core.App;
using BambuMaster.Core.Model;
using BambuMaster.Tray;

namespace BambuMaster.Core.Tests.Windows;

/// <summary>The tray icon never stays an empty slot in the taskbar (#37).</summary>
public class TrayIconTests
{
    [Fact]
    public Task EveryLookIsDrawn() => OnUiThread(() =>
    {
        foreach (var state in Enum.GetValues<JobState>().Cast<JobState?>().Append(null))
            foreach (var offline in new[] { false, true })
                foreach (var percent in new[] { null, "7", "57", "100" })
                    foreach (var pixels in new[] { 16, 20, 24, 32, 48 })
                        Assert.False(TrayGlyph.IsBlank(TrayGlyph.Render(new TrayGlyph.Look(state, 0.5, Alert: true, offline, percent), pixels)));
    });

    /// <summary>Right after sign-in WPF can hand back empty pictures: the app's icon stands in, and the state shows as soon
    /// as drawing works, without anything about the printer changing.</summary>
    [Fact]
    public Task ABlankPictureIsReplacedAndDrawnAgain() => OnUiThread(() =>
    {
        var blanks = 2;
        TrayGlyph.Rasterize = (visual, pixels) => blanks-- > 0 ? TrayGlyph.Draw(new DrawingVisual(), pixels) : TrayGlyph.Draw(visual, pixels);
        try
        {
            using var store = new PrinterStore(new PrinterStore.Services
            {
                Settings = new AppSettings(null), History = new HistoryStore(null), Secrets = new MemorySecretStore(), Arguments = ["--demo", "unconfigured"],
            });
            using var tray = new TrayIcon(store, visible: false);
            Assert.False(tray.ShowsState);
            var until = DateTime.UtcNow.AddSeconds(10);
            while (!tray.ShowsState && DateTime.UtcNow < until) Pump(TimeSpan.FromMilliseconds(50));
            Assert.True(tray.ShowsState);
        }
        finally { TrayGlyph.Rasterize = TrayGlyph.Draw; }
    });

    private static void Pump(TimeSpan time)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = time };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static async Task OnUiThread(Action test)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            try { test(); done.SetResult(); }
            catch (Exception e) { done.SetException(e); }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
    }
}
