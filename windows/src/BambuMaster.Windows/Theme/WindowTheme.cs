using System.Windows;
using System.Windows.Media;
using D = DesignMaster.DesignColours;

namespace BambuMaster.Theme;

/// <summary>Resource keys only the main window uses, on top of <see cref="ThemeKeys"/>: its background, title bar, and the
/// surfaces and controls of the cards.</summary>
public static class WindowKeys
{
    public const string WindowBackground = "Bb.Window.Background";
    public const string TitleBar = "Bb.Window.TitleBar";
    /// <summary>Rows, tiles and panels inside a card.</summary>
    public const string InsetFill = "Bb.Inset.Fill";
    /// <summary>The square behind a card's icon.</summary>
    public const string IconTile = "Bb.IconTile.Fill";
    /// <summary>Tabs of the menu that aren't picked: hover and pressed.</summary>
    public const string NavHover = "Bb.Nav.Hover";
    public const string NavPressed = "Bb.Nav.Pressed";
    /// <summary>The caption's close button on hover.</summary>
    public const string CloseHover = "Bb.Caption.Close";
    /// <summary>Text boxes: rest and focused fill, the bottom line at rest.</summary>
    public const string FieldFill = "Bb.Field.Fill";
    public const string FieldFocused = "Bb.Field.Focused";
    public const string StrongStroke = "Bb.Stroke.Strong";
    /// <summary>A radio or a set of toggles that is off.</summary>
    public const string OffFill = "Bb.Off.Fill";
    /// <summary>A switch that is off, its edge, and the knob.</summary>
    public const string SwitchOff = "Bb.Switch.Off";
    public const string SwitchStroke = "Bb.Switch.Stroke";
    public const string SwitchKnob = "Bb.Switch.Knob";
}

/// <summary>The window's dictionary: the panel's (<see cref="ThemeResources.Create"/>) with the window's own surfaces over it
/// (the shared design guide lists the colours) plus <see cref="WindowKeys"/>. High contrast keeps the system's colours.</summary>
public static class WindowTheme
{
    /// <summary>For the inside of a card: anything drawn as a card there sits in it, a shade darker.</summary>
    public static ResourceDictionary Nested { get; private set; } = [];

    /// <summary>The app's gradient, left to right.</summary>
    private static readonly Color GradientStart = Palette.Rgb(0x22D3EE), GradientEnd = Palette.Rgb(0xA855F7);

    /// <summary>One theme's surfaces, as <c>0xRRGGBB</c>.</summary>
    private sealed record Surfaces(uint Background, uint Card, uint Raised, uint Line, uint StrongLine, uint Text, uint Dim, uint Faint, uint Inset);

    private static readonly Surfaces Dark = new(D.Dark.Background, D.Dark.Card, D.Dark.Raised, D.Dark.Line, D.Dark.StrongLine,
        D.Dark.Text, D.Dark.TextSecondary, D.Dark.TextFaint, D.Dark.Inset);
    private static readonly Surfaces Light = new(D.Light.Background, D.Light.Card, D.Light.Raised, D.Light.Line, D.Light.StrongLine,
        D.Light.Text, D.Light.TextSecondary, D.Light.TextFaint, D.Light.Inset);

    public static ResourceDictionary Create(ThemeVariant variant)
    {
        var d = ThemeResources.Create(variant);
        if (variant == ThemeVariant.HighContrast) HighContrast(d);
        else Fill(d, variant == ThemeVariant.Dark ? Dark : Light, variant == ThemeVariant.Dark);
        Nested = new ResourceDictionary
        {
            [ThemeKeys.CardFill] = d[WindowKeys.InsetFill], [ThemeKeys.CardStroke] = d[ThemeKeys.CardStroke],
        };
        return d;
    }

    private static void Fill(ResourceDictionary d, Surfaces s, bool dark)
    {
        void Put(string key, uint color) => d[key] = Palette.Brush(Palette.Rgb(color));
        var accent = AppTheme.Accent.Fill(dark);
        uint Accented(double amount) => Core.App.Appearance.Mix(s.Raised, accent, amount);

        var background = new LinearGradientBrush(Palette.Rgb(Core.App.Appearance.Mix(s.Background, s.Card, 0.45)),
            Palette.Rgb(Core.App.Appearance.Mix(s.Background, 0x000000, dark ? 0.15 : 0.03)), 90);
        background.Freeze();
        d[WindowKeys.WindowBackground] = background;
        Put(WindowKeys.TitleBar, Core.App.Appearance.Mix(s.Background, dark ? 0x000000u : 0xFFFFFFu, 0.3));
        Put(WindowKeys.InsetFill, s.Inset);
        Put(WindowKeys.IconTile, Accented(0.08));
        Put(WindowKeys.NavHover, Accented(0.13));
        Put(WindowKeys.NavPressed, Accented(0.06));
        Put(WindowKeys.CloseHover, 0xC42B1C);

        Put(ThemeKeys.TextPrimary, s.Text);
        Put(ThemeKeys.TextSecondary, s.Dim);
        Put(ThemeKeys.TextTertiary, s.Faint);
        Put(ThemeKeys.TextLink, accent);
        Put(ThemeKeys.FocusOuter, accent);
        Put(ThemeKeys.PanelBackground, s.Card);
        Put(ThemeKeys.CardFill, s.Card);
        Put(ThemeKeys.CardStroke, s.Line);
        Put(ThemeKeys.SubtleHover, Accented(0.13));
        Put(ThemeKeys.SubtlePressed, Accented(0.06));
        Put(ThemeKeys.ControlFill, s.Raised);
        Put(ThemeKeys.ControlHover, Accented(0.13));
        Put(ThemeKeys.ControlPressed, Accented(0.06));
        Put(ThemeKeys.ControlStroke, s.StrongLine);
        Put(ThemeKeys.Track, s.Line);
        Put(ThemeKeys.Divider, s.Line);
        Put(ThemeKeys.FlyoutFill, s.Raised);
        Put(ThemeKeys.FlyoutStroke, s.StrongLine);

        Put(ThemeKeys.TextOnAccent, 0x0A1228);
        d[ThemeKeys.AccentFill] = Gradient(0);
        d[ThemeKeys.AccentHover] = Gradient(0.14);
        d[ThemeKeys.AccentPressed] = Gradient(0.28);

        Put(WindowKeys.FieldFill, s.Inset);
        Put(WindowKeys.FieldFocused, s.Inset);
        Put(WindowKeys.StrongStroke, s.Faint);
        Put(WindowKeys.OffFill, s.Inset);
        Put(WindowKeys.SwitchOff, s.StrongLine);
        d[WindowKeys.SwitchStroke] = Brushes.Transparent;
        Put(WindowKeys.SwitchKnob, dark ? s.Text : 0xFFFFFFu);
    }

    /// <summary>Lighter by <paramref name="lift"/>: the text on it is dark, so it only gets easier to read.</summary>
    private static LinearGradientBrush Gradient(double lift)
    {
        var brush = new LinearGradientBrush(SpoolArt.Mix(GradientStart, Colors.White, lift), SpoolArt.Mix(GradientEnd, Colors.White, lift), 0);
        brush.Freeze();
        return brush;
    }

    private static void HighContrast(ResourceDictionary d)
    {
        void Put(string key, Color color) => d[key] = Palette.Brush(color);
        foreach (var key in new[]
        {
            WindowKeys.WindowBackground, WindowKeys.TitleBar, WindowKeys.InsetFill, WindowKeys.IconTile, WindowKeys.NavHover, WindowKeys.NavPressed,
            WindowKeys.CloseHover, WindowKeys.FieldFill, WindowKeys.FieldFocused, WindowKeys.OffFill, WindowKeys.SwitchOff,
        }) Put(key, SystemColors.WindowColor);
        Put(WindowKeys.StrongStroke, SystemColors.WindowTextColor);
        Put(WindowKeys.SwitchStroke, SystemColors.WindowTextColor);
        Put(WindowKeys.SwitchKnob, SystemColors.WindowTextColor);
    }
}
