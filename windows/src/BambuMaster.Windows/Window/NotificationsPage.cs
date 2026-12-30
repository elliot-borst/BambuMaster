using System.Windows;
using BambuMaster.Core;
using BambuMaster.Theme;
using Microsoft.Win32;

namespace BambuMaster.AppWindow;

/// <summary>Which print events post a notification, and a way to Windows Settings when Windows has them turned off
///.</summary>
internal sealed class NotificationsPage(WindowContext ctx) : Page(ctx)
{
    private readonly Region _banner = new();
    private DateTime _checkedAt = DateTime.MinValue;

    public override FrameworkElement Build()
    {
        var group = W.Group(Loc.T("Notify me when"), "", out var body);
        body.Children.Add(W.Switch(Loc.T("Print finished"), Store.NotifyFinished, on => Store.NotifyFinished = on));
        body.Children.Add(W.Switch(Loc.T("Print failed, canceled or an error"), Store.NotifyFailed, on => Store.NotifyFailed = on));
        body.Children.Add(W.Switch(Loc.T("Print paused (filament runout, user)"), Store.NotifyPaused, on => Store.NotifyPaused = on));
        body.Children.Add(W.Switch(Loc.T("Print started"), Store.NotifyStarted, on => Store.NotifyStarted = on));
        // Windows only: a sample, to see where notifications appear and how they sound.
        if (Ctx.Services.TestNotification is { } test)
        {
            body.Children.Add(W.Divider());
            body.Children.Add(W.Row(Loc.T("Send a sample notification to see how it looks."), W.Button(Loc.T("Send Test Notification"), test, small: true)));
        }
        return new Stack
        {
            Spacing = 22,
            Children =
            {
                W.PageHeader(Loc.T("Notifications"), Loc.T("BambuMaster tells you when a print needs you, even while its window is closed.")),
                _banner.Host, group,
            },
        };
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
