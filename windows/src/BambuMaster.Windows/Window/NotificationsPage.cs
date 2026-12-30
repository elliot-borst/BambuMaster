using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using BambuMaster.Core;
using BambuMaster.Theme;
using Microsoft.Win32;

namespace BambuMaster.AppWindow;

/// <summary>Which print events post a notification, and a way to Windows Settings when Windows has them turned off,
/// with a picture of one.</summary>
internal sealed class NotificationsPage(WindowContext ctx) : Page(ctx)
{
    private readonly Region _banner = new();
    private DateTime _checkedAt = DateTime.MinValue;

    public override FrameworkElement Build()
    {
        var events = new System.Windows.Controls.Primitives.UniformGrid { Columns = 1 };
        void Event(string title, string glyph, Color tint, bool on, Action<bool> changed)
        {
            var icon = Icons.Glyph(glyph, 20, null, Ctx.Ink(tint));
            icon.Margin = new Thickness(0, 0, 16, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            var row = Ui.Columns("Auto", "*");
            var setting = W.Switch(title, on, changed);
            setting.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(Ui.At(icon, 0));
            row.Children.Add(Ui.At(setting, 1));
            var inset = W.Inset(row, new Thickness(20, 12, 20, 12));
            inset.Margin = new Thickness(0, 0, 0, events.Children.Count == 3 ? 0 : 12);
            events.Children.Add(inset);
        }
        Event(Loc.T("Print finished"), Icons.Done, Palette.Finished, Store.NotifyFinished, on => Store.NotifyFinished = on);
        Event(Loc.T("Print failed, canceled or an error"), Icons.Warning, Palette.Failed, Store.NotifyFailed, on => Store.NotifyFailed = on);
        Event(Loc.T("Print paused (filament runout, user)"), Icons.Pause, Palette.Paused, Store.NotifyPaused, on => Store.NotifyPaused = on);
        Event(Loc.T("Print started"), Icons.Play, Palette.Accent, Store.NotifyStarted, on => Store.NotifyStarted = on);
        var which = W.Group(Loc.T("Notify me when"), AppPage.Notifications.Glyph(), events,
            Loc.T("BambuMaster tells you when a print needs you, even while its window is closed."));

        // A sample, to see where notifications appear and how they sound.
        var body = new Stack { Spacing = 20, VerticalAlignment = VerticalAlignment.Center, Children = { Sample() } };
        if (Ctx.Services.TestNotification is { } test)
        {
            var send = W.Button(Loc.T("Send Test Notification"), test, accent: true);
            send.HorizontalAlignment = HorizontalAlignment.Center;
            body.Children.Add(send);
        }
        var sample = W.Group(Loc.T("Notifications"), AppPage.Tray.Glyph(), body, Loc.T("Send a sample notification to see how it looks."));
        _banner.Host.Margin = new Thickness(0, 0, 0, W.Gap);
        return W.Rows((_banner.Host, GridLength.Auto), (W.Side((which, 1.4), (sample, 1)), W.Star));
    }

    /// <summary>A finished print's notification as Windows draws one.</summary>
    private AccessibleCard Sample()
    {
        var title = Loc.T("Print finished");
        var name = Store.Current?.Config.Name ?? "BambuMaster";
        var app = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        if (W.AppIcon(32) is { } icon) app.Children.Add(new DecorativeImage { Source = icon, Width = 16, Height = 16, Margin = new Thickness(0, 0, 8, 0) });
        app.Children.Add(Ui.Text("BambuMaster", WRamp.Note, null, ThemeKeys.TextSecondary));
        var toast = new AccessibleCard
        {
            Child = new StackPanel { Children = { app, Ui.Text(title, WRamp.Body, FontWeights.SemiBold), Ui.Text(name, WRamp.Body, null, ThemeKeys.TextSecondary) } },
            CornerRadius = Metrics.Overlay, Padding = new Thickness(16, 14, 16, 16), BorderThickness = new Thickness(1), MaxWidth = 380, MinWidth = 300,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        toast.SetResourceReference(Border.BackgroundProperty, ThemeKeys.FlyoutFill);
        toast.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.FlyoutStroke);
        AutomationProperties.SetName(toast, $"{title}, {name}");
        return toast;
    }

    /// <summary>Checks Windows' switches again now and then, so the banner goes once they're back on.</summary>
    public override void Refresh()
    {
        if (DateTime.UtcNow - _checkedAt < TimeSpan.FromSeconds(2)) return;
        _checkedAt = DateTime.UtcNow;
        var off = !Ctx.Services.Offscreen && TurnedOff(Ctx.Services.ToastsEnabled);
        _banner.Show(off.ToString(), () => off
            ? W.InfoBar(Palette.Paused, "", Loc.T("Notifications for BambuMaster are turned off in Windows Settings."), Ctx,
                W.Button(Loc.T("Open Settings"), () => W.Open("ms-settings:notifications"), small: true))
            : null);
    }

    /// <summary>Notifications are off for every app (Settings → System → Notifications), or for BambuMaster's entry
    /// there. Asks Windows for BambuMaster's AppUserModelID (<paramref name="toasts"/>, the app's toast notifier); where
    /// that can't answer, reads what the Settings page writes in the registry.</summary>
    internal static bool TurnedOff(Func<bool?>? toasts)
    {
        if (toasts?.Invoke() is { } allowed) return !allowed;
        try
        {
            using (var push = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications"))
            {
                if (push?.GetValue("ToastEnabled") is int enabled && enabled == 0) return true;
            }
            using var app = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\{Notifications.AppIdentity.Id}");
            return app?.GetValue("Enabled") is int on && on == 0;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return false;
        }
    }
}
