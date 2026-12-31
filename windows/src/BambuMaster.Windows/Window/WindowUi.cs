using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using BambuMaster.Theme;
using BambuMaster.TrayPanel;

namespace BambuMaster.AppWindow;

/// <summary>The window's type ramp (DESIGN.md).</summary>
internal static class WRamp
{
    public const double PageTitle = 28;
    public const double Subtitle = 14;
    public const double GroupTitle = 15.5;
    public const double Body = 14;
    public const double Detail = 13;
    public const double Note = 12;
}

/// <summary>Building blocks of the window's pages, after the PageHeader, SettingsGroup, SettingsRow,
/// SettingsToggle and DetailRow.</summary>
internal static class W
{
    /// <summary>The page's title, a line under it, and something on the right (a button, the refresh control).</summary>
    public static Grid PageHeader(string title, string? subtitle, UIElement? trailing = null) =>
        PageHeader(Ui.Text(title, WRamp.PageTitle, FontWeights.SemiBold, display: true), subtitle is null ? null : Subtitle(subtitle), trailing);

    public static Grid PageHeader(UIElement title, UIElement? subtitle, UIElement? trailing)
    {
        var grid = Ui.Columns("*", "Auto");
        grid.Margin = new Thickness(0, 0, 0, 4);
        var titles = new Stack { Spacing = 4, VerticalAlignment = VerticalAlignment.Bottom, Children = { title } };
        if (subtitle is not null) titles.Children.Add(subtitle);
        grid.Children.Add(Ui.At(titles, 0));
        if (trailing is FrameworkElement t)
        {
            t.VerticalAlignment = VerticalAlignment.Bottom;
            t.Margin = new Thickness(16, 0, 0, 0);
            grid.Children.Add(Ui.At(t, 1));
        }
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        return grid;
    }

    public static TextBlock Subtitle(string text) => Ui.Paragraph(text, WRamp.Subtitle);

    /// <summary>Between cards.</summary>
    public const double Gap = 18;

    /// <summary>A titled card: an icon tile, the title with a line under it, something on the right, and a body of rows.</summary>
    public static AccessibleGroup Group(string title, UIElement icon, out Stack body, string? subtitle = null, UIElement? trailing = null)
    {
        body = new Stack { Spacing = 14 };
        return Group(title, icon, body, subtitle, trailing);
    }

    /// <summary>The same card around <paramref name="content"/>, which gets the rest of the card's height.</summary>
    public static AccessibleGroup Group(string title, UIElement icon, FrameworkElement content, string? subtitle = null, UIElement? trailing = null)
    {
        if (icon is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Center;
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        var tile = new Border { Width = 34, Height = 34, CornerRadius = Metrics.Control, BorderThickness = new Thickness(1), Child = icon, Margin = new Thickness(0, 0, 12, 0) };
        tile.SetResourceReference(Border.BackgroundProperty, WindowKeys.IconTile);
        tile.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.ControlStroke);
        var label = Ui.Text(title, WRamp.GroupTitle, FontWeights.SemiBold);
        AutomationProperties.SetHeadingLevel(label, AutomationHeadingLevel.Level2);
        var titles = new Stack { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { label } };
        if (subtitle is not null) titles.Children.Add(Ui.Paragraph(subtitle, WRamp.Note));
        var header = Ui.Columns("Auto", "*", "Auto");
        header.Children.Add(Ui.At(tile, 0));
        header.Children.Add(Ui.At(titles, 1));
        if (trailing is FrameworkElement t)
        {
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(12, 0, 0, 0);
            header.Children.Add(Ui.At(t, 2));
        }
        content.Margin = new Thickness(0, 16, 0, 0);
        // What's drawn as a card in here sits in this one.
        content.Resources.MergedDictionaries.Add(WindowTheme.Nested);
        var card = new AccessibleGroup { Child = Rows((header, GridLength.Auto), (content, Star)), CornerRadius = Metrics.Card, Padding = new Thickness(20, 18, 20, 18), BorderThickness = new Thickness(1) };
        Ui.Tint(card, null);
        // A group named by its heading (which may change later), like a GroupBox.
        AutomationProperties.SetLabeledBy(card, label);
        return card;
    }

    public static AccessibleGroup Group(string title, string glyph, out Stack body, string? subtitle = null, UIElement? trailing = null) =>
        Group(title, CardIcon(glyph), out body, subtitle, trailing);

    public static AccessibleGroup Group(string title, string glyph, FrameworkElement content, string? subtitle = null, UIElement? trailing = null) =>
        Group(title, CardIcon(glyph), content, subtitle, trailing);

    private static TextBlock CardIcon(string glyph) => Icons.Glyph(glyph, 15, ThemeKeys.TextLink);

    public static readonly GridLength Star = new(1, GridUnitType.Star);

    /// <summary>Elements under each other, each with its row's height.</summary>
    public static Grid Rows(params (FrameworkElement Element, GridLength Height)[] rows)
    {
        var grid = new Grid();
        for (var i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = rows[i].Height });
            grid.Children.Add(Ui.At(rows[i].Element, 0, i));
        }
        return grid;
    }

    /// <summary>Cards side by side, each with its share of the width and all of the height.</summary>
    public static Grid Side(params (FrameworkElement Element, double Share)[] columns)
    {
        var grid = new Grid();
        for (var i = 0; i < columns.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(columns[i].Share, GridUnitType.Star) });
            columns[i].Element.Margin = new Thickness(i == 0 ? 0 : Gap / 2, 0, i == columns.Length - 1 ? 0 : Gap / 2, 0);
            grid.Children.Add(Ui.At(columns[i].Element, i));
        }
        return grid;
    }

    /// <summary>A row in a card, on its own darker panel.</summary>
    public static Border Inset(UIElement child, Thickness padding)
    {
        var inset = new Border { Child = child, CornerRadius = Metrics.Control, Padding = padding, BorderThickness = new Thickness(1) };
        inset.SetResourceReference(Border.BackgroundProperty, WindowKeys.InsetFill);
        inset.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.CardStroke);
        return inset;
    }

    /// <summary>A title on the left, a control on the right.</summary>
    public static Grid Row(string title, UIElement content)
    {
        var grid = Ui.Columns("*", "Auto");
        var label = Ui.Text(title, WRamp.Body);
        label.TextTrimming = TextTrimming.None;
        label.TextWrapping = TextWrapping.Wrap;
        grid.Children.Add(Ui.At(label, 0));
        if (content is FrameworkElement fe)
        {
            fe.Margin = new Thickness(12, 0, 0, 0);
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        grid.Children.Add(Ui.At(content, 1));
        return grid;
    }

    /// <summary>A setting with a switch.</summary>
    public static Grid Switch(string title, bool on, Action<bool> changed, out ToggleSwitch toggle)
    {
        toggle = ToggleSwitch.For(title, on, changed);
        return Row(title, toggle);
    }

    public static Grid Switch(string title, bool on, Action<bool> changed) => Switch(title, on, changed, out _);

    /// <summary>A Settings row (DesignMaster): the label at 14 with its note under it at 12, and the control at the right
    /// edge, or under the label when it needs the width. <paramref name="more"/> goes under the note (a warning, an error).</summary>
    public static Grid Setting(string title, string? note, UIElement? control, bool controlBelow = false, params UIElement?[] more)
    {
        var label = Ui.Text(title, WRamp.Body);
        label.TextTrimming = TextTrimming.None;
        label.TextWrapping = TextWrapping.Wrap;
        var text = new Stack { Spacing = 3, VerticalAlignment = VerticalAlignment.Center, Children = { label } };
        if (note is not null) text.Children.Add(Note(note));
        var grid = Ui.Columns("*", "Auto");
        grid.Children.Add(Ui.At(text, 0));
        if (control is FrameworkElement fe)
        {
            fe.VerticalAlignment = VerticalAlignment.Center;
            if (controlBelow)
            {
                fe.Margin = new Thickness(0, 10, 0, 0);
                fe.HorizontalAlignment = HorizontalAlignment.Left;
                text.Children.Add(fe);
            }
            else
            {
                fe.Margin = new Thickness(16, 0, 0, 0);
                grid.Children.Add(Ui.At(fe, 1));
            }
        }
        foreach (var extra in more)
        {
            if (extra is null) continue;
            if (extra is FrameworkElement e) e.Margin = new Thickness(0, 8, 0, 0);
            text.Children.Add(extra);
        }
        return grid;
    }

    /// <summary>Settings rows, 12 above and below each, with a 1 px line between them.</summary>
    public static StackPanel Settings(params UIElement[] rows)
    {
        var list = new StackPanel();
        for (var i = 0; i < rows.Length; i++)
        {
            var row = new Border { Child = rows[i], Padding = new Thickness(0, 12, 0, 12), BorderThickness = new Thickness(0, i == 0 ? 0 : 1, 0, 0) };
            row.SetResourceReference(Border.BorderBrushProperty, ThemeKeys.Divider);
            list.Children.Add(row);
        }
        return list;
    }

    /// <summary>A choice of a few, side by side in a header bar (38 high, tabs 32): the picked one carries the gradient.</summary>
    public static Border Choice<T>(string name, IReadOnlyList<(T Value, string Title)> options, Func<T> current, Action<T> pick)
    {
        var list = new ChoiceList { Orientation = Orientation.Horizontal };
        AutomationProperties.SetName(list, name);
        KeyboardNavigation.SetDirectionalNavigation(list, KeyboardNavigationMode.Contained);
        var buttons = new List<(ChromeButton Button, TextBlock Label, T Value)>();
        void Paint()
        {
            var picked = current();
            foreach (var (button, label, value) in buttons)
            {
                var on = EqualityComparer<T>.Default.Equals(value, picked);
                button.Selected = on;
                label.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
                label.SetResourceReference(TextBlock.ForegroundProperty, on ? ThemeKeys.TextOnAccent : ThemeKeys.TextSecondary);
                button.Look = on
                    ? new ButtonLook(ThemeKeys.AccentFill, ThemeKeys.AccentFill, ThemeKeys.AccentPressed)
                    : new ButtonLook(null, WindowKeys.NavHover, WindowKeys.NavPressed);
            }
        }
        foreach (var (value, title) in options)
        {
            var label = Ui.Text(title, 13);
            var button = new ChromeButton
            {
                Content = label, Height = 32, CornerRadius = new CornerRadius(9), Padding = new Thickness(14, 0, 14, 1),
                Margin = new Thickness(1, 0, 1, 0), Role = AutomationControlType.ListItem,
            };
            AutomationProperties.SetName(button, title);
            button.Click += (_, _) => { pick(value); Paint(); };
            buttons.Add((button, label, value));
            list.Children.Add(button);
        }
        Paint();
        var bar = WindowView.HeaderPill(list, new Thickness(2));
        bar.HorizontalAlignment = HorizontalAlignment.Left;
        return bar;
    }

    /// <summary>A secondary note under a setting. <c>**bold**</c> as in the catalog keys.</summary>
    public static TextBlock Note(string text, string brushKey = ThemeKeys.TextSecondary, double size = WRamp.Note)
    {
        var block = Ui.Paragraph("", size, brushKey);
        Rich(block, text);
        return block;
    }

    /// <summary>Fills a text block from Markdown-ish text: <c>**…**</c> is bold, the rest plain.</summary>
    public static void Rich(TextBlock block, string text)
    {
        block.Inlines.Clear();
        var parts = text.Split("**");
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0) continue;
            var run = new Run(parts[i]);
            if (i % 2 == 1) run.FontWeight = FontWeights.SemiBold;
            block.Inlines.Add(run);
        }
    }

    public static Border Divider()
    {
        var line = new Border { Height = 1, Margin = new Thickness(0, 2, 0, 2) };
        line.SetResourceReference(Border.BackgroundProperty, ThemeKeys.Divider);
        return line;
    }

    /// <summary>A Windows button: standard, or the accent one for the main action.</summary>
    public static ChromeButton Button(string text, Action? click, bool accent = false, bool small = false, string? glyph = null)
    {
        var label = Ui.Text(text, small ? WRamp.Detail : WRamp.Body, accent ? FontWeights.SemiBold : FontWeights.Normal,
            accent ? ThemeKeys.TextOnAccent : ThemeKeys.TextPrimary);
        UIElement content = label;
        if (glyph is not null)
        {
            label.Margin = new Thickness(8, 0, 0, 0);
            content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Icons.Glyph(glyph, small ? 12 : 14, accent ? ThemeKeys.TextOnAccent : ThemeKeys.TextPrimary), label } };
        }
        var button = new ChromeButton
        {
            Look = accent ? ButtonLook.Accent : ButtonLook.Standard, Content = content,
            Height = small ? 28 : 32, Padding = new Thickness(small ? 10 : 12, 0, small ? 10 : 12, 1),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        AutomationProperties.SetName(button, text);
        if (click is not null) button.Click += (_, _) => click();
        return button;
    }

    private static readonly Dictionary<int, System.Windows.Media.Imaging.BitmapImage?> AppIcons = [];

    /// <summary>BambuMaster's icon (AppIcon.png beside the exe, as toasts show it) decoded at <paramref name="pixels"/>
    /// wide; null in a build without the file.</summary>
    public static System.Windows.Media.Imaging.BitmapImage? AppIcon(int pixels)
    {
        if (AppIcons.TryGetValue(pixels, out var cached)) return cached;
        System.Windows.Media.Imaging.BitmapImage? image = null;
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "AppIcon.png");
        if (System.IO.File.Exists(path))
        {
            try
            {
                image = new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit();
                image.UriSource = new Uri(path);
                image.DecodePixelWidth = pixels;
                image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                image.EndInit();
                image.Freeze();
            }
            catch (Exception e) when (e is System.IO.IOException or NotSupportedException or UnauthorizedAccessException or InvalidOperationException)
            {
                image = null;
            }
        }
        return AppIcons[pixels] = image;
    }

    /// <summary>A text button in the link colour.</summary>
    public static ChromeButton Link(string text, Action click, string? glyph = null, double size = WRamp.Detail)
    {
        var label = Ui.Text(text, size, null, ThemeKeys.TextLink);
        UIElement content = label;
        if (glyph is not null)
        {
            label.Margin = new Thickness(8, 0, 0, 0);
            var icon = Icons.Glyph(glyph, size, ThemeKeys.TextLink);
            icon.Width = 18;
            content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, label } };
        }
        var button = new ChromeButton { Content = content, Padding = new Thickness(6, 3, 6, 4), HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(button, text);
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>"Speed ……… Standard (100%)", read as "Speed: Standard (100%)".</summary>
    public static FrameworkElement DetailRow(string title, string value, FrameworkElement? icon = null)
    {
        var grid = Ui.Columns("Auto", "Auto", "*");
        var slot = new Border { Width = 16, Margin = new Thickness(0, 0, 8, 0), Child = icon, VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(Ui.At(slot, 0));
        grid.Children.Add(Ui.At(Ui.Text(title, WRamp.Detail, null, ThemeKeys.TextSecondary), 1));
        var text = Ui.Text(value, WRamp.Detail, FontWeights.SemiBold);
        text.TextAlignment = TextAlignment.Right;
        text.HorizontalAlignment = HorizontalAlignment.Right;
        text.TextWrapping = TextWrapping.Wrap;
        text.TextTrimming = TextTrimming.None;
        text.Margin = new Thickness(12, 0, 0, 0);
        grid.Children.Add(Ui.At(text, 2));
        return Ui.ReadAsOne(grid, $"{title}: {value}");
    }

    public static FrameworkElement Glyph(string glyph) => Icons.Glyph(glyph, 13, ThemeKeys.TextSecondary);

    public static FrameworkElement Vector(Icons.Vector icon, WindowContext ctx) => Icons.Draw(icon, 13, ctx.Brush(ThemeKeys.TextSecondary));

    /// <summary>A card of rows.</summary>
    public static Border Card(UIElement child, double padding = 14, Color? tint = null) =>
        Ui.Card(child, Metrics.Card, new Thickness(padding), tint);

    /// <summary>A message across the page (Windows' InfoBar): an icon in the tint, the text, an optional button.</summary>
    public static Border InfoBar(Color tint, string glyph, string text, WindowContext ctx, UIElement? action = null)
    {
        var grid = Ui.Columns("Auto", "*", "Auto");
        var icon = Icons.Glyph(glyph, 16, null, ctx.Ink(tint));
        icon.Margin = new Thickness(0, 0, 12, 0);
        icon.VerticalAlignment = VerticalAlignment.Top;
        grid.Children.Add(Ui.At(icon, 0));
        var message = Note(text, ThemeKeys.TextPrimary, WRamp.Detail);
        message.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(Ui.At(message, 1));
        if (action is FrameworkElement a)
        {
            a.Margin = new Thickness(12, 0, 0, 0);
            a.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(Ui.At(a, 2));
        }
        // Named by its message, its button inside, and read out when it appears.
        var group = Announce.WhenShown(Ui.Group(grid, text.Replace("**", "", StringComparison.Ordinal)));
        return Ui.Card(group, Metrics.Card, new Thickness(14, 12, 14, 12), tint);
    }

    /// <summary>Nothing to show yet: a large faint icon, a title and why.</summary>
    public static Border Empty(string glyph, string title, string detail)
    {
        var icon = Icons.Glyph(glyph, 36, ThemeKeys.TextTertiary);
        var heading = Ui.Text(title, 16, FontWeights.SemiBold);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        var note = Ui.Paragraph(detail, WRamp.Detail);
        note.TextAlignment = TextAlignment.Center;
        note.HorizontalAlignment = HorizontalAlignment.Center;
        var stack = new Stack { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Children = { icon, heading, note } };
        stack.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Card(stack, Metrics.Card, new Thickness(24, 50, 24, 50));
    }

    /// <summary>Opens a link or an <c>ms-settings:</c> page; nothing in snapshots.</summary>
    public static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            // Nothing handles it (a stripped-down Windows without Settings): nothing more to do.
        }
    }

    public static void Open(Uri url) => Open(url.AbsoluteUri);
}

/// <summary>A drop-down button (Windows' ComboBox look): the current choice (with its <see cref="Icon"/>, if it has
/// one) and a chevron; a click opens a menu of the choices with a check beside the current one.</summary>
internal sealed class Dropdown : ChromeButton
{
    private readonly TextBlock _text = Ui.Text("", WRamp.Body);
    private readonly Border _icon = new() { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly ResourceDictionary _theme;
    private readonly Func<IReadOnlyList<MenuEntry>> _entries;

    public Dropdown(string name, ResourceDictionary theme, Func<IReadOnlyList<MenuEntry>> entries, double width = 240)
    {
        _theme = theme;
        _entries = entries;
        Look = ButtonLook.Standard;
        Width = width;
        Height = 32;
        Padding = new Thickness(11, 0, 10, 1);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var grid = Ui.Columns("Auto", "*", "Auto");
        grid.Children.Add(Ui.At(_icon, 0));
        grid.Children.Add(Ui.At(_text, 1));
        var chevron = Icons.Glyph(Icons.ChevronDown, 11);
        chevron.Margin = new Thickness(8, 1, 0, 0);
        grid.Children.Add(Ui.At(chevron, 2));
        Content = grid;
        Expanded = false;
        AutomationProperties.SetName(this, name);
        Click += (_, _) => MenuPopup.Show(this, _theme, _entries());
    }

    public string Text
    {
        get => _text.Text;
        set
        {
            _text.Text = value;
            AutomationProperties.SetItemStatus(this, value);
        }
    }

    /// <summary>A picture before the choice (the accent's swatch); null for none.</summary>
    public UIElement? Icon
    {
        get => _icon.Child;
        set
        {
            _icon.Child = value;
            _icon.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}

/// <summary>The options of a <see cref="W.Choice{T}"/>: a list to screen readers, so they say "1 of 3".</summary>
internal sealed class ChoiceList : StackPanel
{
    protected override AutomationPeer OnCreateAutomationPeer() => new GroupPeer(this, AutomationControlType.List);
}
