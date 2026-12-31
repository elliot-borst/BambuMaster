using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using BambuMaster.Core;
using BambuMaster.Theme;
using BambuMaster.TrayPanel;

namespace BambuMaster.AppWindow;

/// <summary>DesignMaster's dialog: a box with the title that asks, what will happen and the buttons, the action on the left
/// and Cancel on the right. Inside the main window over the dimmed page when it comes from there; asked from the tray
/// panel or menu it has no window to sit in, so it is a window of its own with the same box.</summary>
internal static class Dialogs
{
    /// <summary>DesignMaster's solid red, dark enough for white text.</summary>
    private static readonly Color SolidRed = Color.FromRgb(0xC4, 0x2B, 0x1C);

    /// <summary>A destructive action and Cancel, which has the focus; true when the action was picked.</summary>
    public static bool Confirm(FrameworkElement from, WindowContext ctx, string title, string detail, string action, string cancel) =>
        Confirm(ViewOf(Window.GetWindow(from)), Window.GetWindow(from), title, detail, action, cancel);

    /// <summary>The same, in <paramref name="view"/> when given, else in a window of its own over <paramref name="owner"/>.</summary>
    public static bool Confirm(WindowView? view, Window? owner, string title, string detail, string action, string cancel) =>
        Show(view, owner, title, detail, close => ConfirmButtons(action, cancel, close));

    /// <summary>The action in solid red on the left and Cancel on the right, equally wide; Cancel takes the focus.</summary>
    internal static (FrameworkElement Buttons, FrameworkElement Focus) ConfirmButtons(string action, string cancel, Action<bool> close)
    {
        var yes = new ChromeButton
        {
            Height = 32, MinWidth = 130, HorizontalAlignment = HorizontalAlignment.Stretch,
            Look = new ButtonLook(null, null, null)
            {
                RestBrush = Palette.Brush(SolidRed), HoverBrush = Palette.Brush(Palette.WithAlpha(SolidRed, 0.9)),
                PressedBrush = Palette.Brush(Palette.WithAlpha(SolidRed, 0.8)),
            },
            Content = new TextBlock { Text = action, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
        };
        AutomationProperties.SetName(yes, action);
        yes.Click += (_, _) => close(true);
        var no = new ChromeButton
        {
            Height = 32, MinWidth = 130, HorizontalAlignment = HorizontalAlignment.Stretch, Look = ButtonLook.Standard,
            IsDefault = true, IsCancel = true, Content = Ui.Text(cancel, 14),
        };
        AutomationProperties.SetName(no, cancel);
        no.Click += (_, _) => close(false);
        var buttons = Ui.Columns("*", "8", "*");
        buttons.Children.Add(Ui.At(yes, 0));
        buttons.Children.Add(Ui.At(no, 2));
        return (buttons, no);
    }

    /// <summary>The single-button alert: something went wrong and the person should know. In the main window when
    /// <paramref name="owner"/> is it, else a window of its own (from the tray), in the app's current theme.</summary>
    public static void Notice(Window? owner, string title, string detail, string ok) =>
        Show(ViewOf(owner), owner, title, detail, close =>
        {
            var button = new ChromeButton
            {
                Height = 32, MinWidth = 130, HorizontalAlignment = HorizontalAlignment.Right, Look = ButtonLook.Accent,
                IsDefault = true, IsCancel = true, Content = Ui.Text(ok, 14, FontWeights.SemiBold, ThemeKeys.TextOnAccent),
            };
            AutomationProperties.SetName(button, ok);
            button.Click += (_, _) => close(true);
            return (button, button);
        });

    private static WindowView? ViewOf(Window? window) => window is MainWindow { IsVisible: true } main ? main.View : null;

    /// <summary>Shows the box until a button closes it (or Esc, or the window closes: false), and returns that answer.</summary>
    private static bool Show(WindowView? view, Window? owner, string title, string detail,
        Func<Action<bool>, (FrameworkElement Buttons, FrameworkElement Focus)> build)
    {
        var result = false;
        Action<bool> end = _ => { };
        var (buttons, focus) = build(answer => end(answer));
        var box = Box(title, detail, buttons);
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            end(false);
        };

        if (view is not null && Window.GetWindow(view) is { } window && view.BeginDialog(box))
        {
            var frame = new DispatcherFrame();
            var before = Keyboard.FocusedElement;
            end = answer =>
            {
                if (!frame.Continue) return;
                result = answer;
                frame.Continue = false;
            };
            void Closing(object? sender, CancelEventArgs e) => end(false);
            window.Closing += Closing;
            box.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => focus.Focus());
            try { Dispatcher.PushFrame(frame); }
            finally
            {
                window.Closing -= Closing;
                view.EndDialog();
                before?.Focus();
            }
            return result;
        }

        // A window that was never shown can't own a dialog.
        if (owner is { IsLoaded: false }) owner = null;
        // Over the tray panel in the panel's own look (always dark, save high contrast); otherwise the app's.
        var variant = (owner as PanelWindow)?.Variant ?? AppTheme.Current;
        box.Margin = new Thickness(24);
        var dialog = new DialogWindow
        {
            Title = "BambuMaster", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = owner is null, Topmost = true,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner, Owner = owner,
            UseLayoutRounding = true, Content = box,
        };
        dialog.Resources.MergedDictionaries.Add(WindowTheme.Create(variant));
        dialog.SetResourceReference(TextElement.FontFamilyProperty, ThemeKeys.FontText);
        end = answer =>
        {
            result = answer;
            if (dialog.IsVisible) dialog.Close();
        };
        dialog.Loaded += (_, _) => focus.Focus();
        dialog.ShowDialog();
        return result;
    }

    /// <summary>The box: the raised colour, the strong line, the menu shadow, radius 15 and padding 24, at most 420 wide; a
    /// title of 20 semibold that asks, what will happen at 14, then the buttons.</summary>
    internal static Border Box(string title, string detail, FrameworkElement buttons)
    {
        var heading = Ui.Paragraph(title, 20, ThemeKeys.TextPrimary, FontWeights.SemiBold);
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level1);
        var body = Ui.Paragraph(detail, 14, ThemeKeys.TextPrimary);
        buttons.Margin = new Thickness(0, 12, 0, 0);
        var group = Ui.Group(new Stack { Spacing = 12, Children = { heading, body, buttons } }, title);
        var box = new Border
        {
            Child = group, MaxWidth = 420, CornerRadius = new CornerRadius(15), Padding = new Thickness(24), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Direction = 270, Opacity = 0.22 },
        };
        box.SetResourceReference(Border.BackgroundProperty, ThemeKeys.FlyoutFill);
        box.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.FlyoutStroke);
        // Tab stays inside the box.
        KeyboardNavigation.SetTabNavigation(box, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetControlTabNavigation(box, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(box, KeyboardNavigationMode.Cycle);
        return box;
    }
}

/// <summary>A dialog with no window to sit in (from the tray panel or menu): the box on its own, borderless.</summary>
internal sealed class DialogWindow : Window;
