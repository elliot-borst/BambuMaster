using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BambuMaster.Core.Imaging;
using BambuMaster.Core.Model;
using BambuMaster.Model3D;

namespace BambuMaster.Core.Tests.Windows;

public class ViewportTests
{
    [Fact]
    public async Task CloseViewportsDetachesLiveSurfacesBeforeTheDeviceIsReleased()
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string? skip = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            dispatcher.InvokeAsync(async () =>
            {
                var window = new Window { Width = 380, Height = 320, ShowActivated = false };
                try
                {
                    // The app's own choice (the graphics card, else WARP), unless BAMBUMASTER_3D is set. Forcing WARP on a PC
                    // with a graphics card makes Helix recreate its device forever (#4): WPF's D3D9 surface is on the card.
                    var views = new StackPanel { Orientation = Orientation.Horizontal };
                    window.Content = views;
                    for (int i = 0; i < 2; i++)
                    {
                        var view = new PrinterModelView(150, 200);
                        view.Show(new PrinterArt.Scene { Shape = PrinterShape.H3C, State = JobState.Idle }, false);
                        views.Children.Add(view);
                    }
                    window.Show();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    // Off when WPF draws in software (over SSH, Remote Desktop): nothing to test there.
                    if (Renderer3D.OffReason is { } off) { skip = off; done.TrySetResult(); return; }
                    Assert.True(PrinterModelView.HasLiveViewports, Renderer3D.Status);
                    PrinterModelView.CloseViewports();
                    Assert.False(PrinterModelView.HasLiveViewports);
                    PrinterModelView.CloseViewports();
                    Renderer3D.ReleaseIfIdle();
                    done.SetResult();
                }
                catch (Exception e) { done.TrySetException(e); }
                finally
                {
                    window.Close();
                    dispatcher.InvokeShutdown();
                }
            });
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(90), TestContext.Current.CancellationToken);
        if (skip is not null) Assert.Skip($"3D is off: {skip}");
    }
}
