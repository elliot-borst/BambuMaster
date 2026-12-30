using System.Windows;

namespace BambuMaster.Theme;

/// <summary>
/// Resource keys of the theme dictionaries (<see cref="ThemeResources"/>). Code sets them with
/// <c>SetResourceReference</c>; XAML pages can use <c>{DynamicResource Bb.Text.Primary}</c>. Values follow Windows 11's
/// Fluent tokens where Windows has one (text, card, control, focus), and the palette for everything BambuMaster's own.
/// </summary>
public static class ThemeKeys
{
    // Text (Fluent TextFillColorPrimary/Secondary/Tertiary).
    public const string TextPrimary = "Bb.Text.Primary";
    public const string TextSecondary = "Bb.Text.Secondary";
    public const string TextTertiary = "Bb.Text.Tertiary";
    public const string TextOnAccent = "Bb.Text.OnAccent";
    /// <summary>Links ("Wiki", "Support this project"): the accent as text.</summary>
    public const string TextLink = "Bb.Text.Link";

    // Surfaces.
    /// <summary>The panel without a backdrop: Windows 10, high contrast, snapshots.</summary>
    public const string PanelBackground = "Bb.Panel.Background";
    public const string PanelStroke = "Bb.Panel.Stroke";
    /// <summary>The module fill (primary at 5 %) = Fluent CardBackgroundFillColorDefault.</summary>
    public const string CardFill = "Bb.Card.Fill";
    public const string CardStroke = "Bb.Card.Stroke";
    /// <summary>Transparent controls on hover and press (Fluent SubtleFillColorSecondary/Tertiary).</summary>
    public const string SubtleHover = "Bb.Subtle.Hover";
    public const string SubtlePressed = "Bb.Subtle.Pressed";
    /// <summary>Standard buttons (Fluent ControlFillColorDefault/Secondary/Tertiary).</summary>
    public const string ControlFill = "Bb.Control.Fill";
    public const string ControlHover = "Bb.Control.Hover";
    public const string ControlPressed = "Bb.Control.Pressed";
    public const string ControlStroke = "Bb.Control.Stroke";
    // Opaque interaction states over video, where translucent control fills would reveal the footage.
    public const string CameraHover = "Bb.Camera.Hover";
    public const string CameraPressed = "Bb.Camera.Pressed";
    /// <summary>Selected toggles (the all-printers switch).</summary>
    public const string ControlSelected = "Bb.Control.Selected";
    /// <summary>Progress and fan tracks.</summary>
    public const string Track = "Bb.Track";
    public const string Divider = "Bb.Divider";
    /// <summary>Menus and tooltips (Fluent AcrylicInAppFillColorDefault, opaque here).</summary>
    public const string FlyoutFill = "Bb.Flyout.Fill";
    public const string FlyoutStroke = "Bb.Flyout.Stroke";
    public const string FocusOuter = "Bb.Focus.Outer";
    public const string FocusInner = "Bb.Focus.Inner";

    // Prominent buttons.
    public const string AccentFill = "Bb.Accent.Fill";
    public const string AccentHover = "Bb.Accent.Hover";
    public const string AccentPressed = "Bb.Accent.Pressed";

    // Fonts.
    public const string FontText = "Bb.Font.Text";
    public const string FontDisplay = "Bb.Font.Display";
    public const string FontIcons = "Bb.Font.Icons";
    public const string FontMono = "Bb.Font.Mono";
}

/// <summary>
/// The type ramp, in DIPs. The original sizes are in the comments. Segoe UI sets smaller than SF Pro at the same
/// size and Windows' smallest comfortable text is 11–12 px, so the 10–11.5 pt captions grow by about a point.
/// </summary>
public static class Ramp
{
    /// <summary>Tertiary labels: "layers", spool amounts.</summary>
    public const double Micro = 11;
    /// <summary>Pills, section labels, spool materials, fleet details.</summary>
    public const double Caption = 11;
    /// <summary>Header subtitle, tile titles.</summary>
    public const double Footnote = 12;
    /// <summary>Job subtitle, timing, card text.</summary>
    public const double Body = 12;
    /// <summary>Buttons, footer.</summary>
    public const double Control = 13;
    /// <summary>Printer name, job name.</summary>
    public const double Title = 14;
    /// <summary>Card titles: "Connect your printer", "Ready to print".</summary>
    public const double CardTitle = 15;
    /// <summary>"Getting ready".</summary>
    public const double Lead = 18;
    /// <summary>Temperatures.</summary>
    public const double Reading = 22;
    /// <summary>The percentage; the % sign is half of it.</summary>
    public const double Hero = 34;
}

/// <summary>Sizes, gaps and corner radii. The radii follow Settings → Appearance → Style: Windows 11's (ControlCornerRadius
/// 4, OverlayCornerRadius 8, cards 8) in the Windows style; in Bambu Glass, the larger, softer radii (20 for the job
/// card, 14 for tiles) scaled toward those so the panel still sits with the rest of Windows. Read when views are built:
/// a change of style rebuilds them.</summary>
public static class Metrics
{
    /// <summary>The panel's width: the Large widget's.</summary>
    public const double PanelWidth = 380;
    /// <summary>Around the panel's content.</summary>
    public const double PanelPadding = 16;
    /// <summary>Between sections.</summary>
    public const double Gap = 10;
    /// <summary>From the work area's edge (Windows 11 flyouts sit 12 px off the taskbar).</summary>
    public const double ScreenMargin = 12;

    private static CornerRadius Styled(double windows, double glass) => new(AppTheme.IsGlass ? glass : windows);

    /// <summary>The job card.</summary>
    public static CornerRadius Hero => Styled(8, 20);
    /// <summary>Cards: connection, setup, filament.</summary>
    public static CornerRadius Card => Styled(8, 18);
    /// <summary>Tiles, issue, toast, update row, list rows.</summary>
    public static CornerRadius Tile => Styled(8, 14);
    /// <summary>Buttons in the window's forms (Bambu Glass: between Fluent's 4 and the 11).</summary>
    public static CornerRadius Control => Styled(4, 8);
    /// <summary>The panel's print controls and its prominent buttons.</summary>
    public static CornerRadius Button => Styled(4, 11);
    /// <summary>Menus and tooltips (Fluent OverlayCornerRadius).</summary>
    public static readonly CornerRadius Overlay = new(8);
    /// <summary>State pills, chips, the light switch: capsules (StatePill, LightToggle). A starting radius;
    /// <see cref="Ui.Capsule{T}"/> keeps it at half the height (a radius larger than that draws elliptical corners in
    /// WPF, not a capsule).</summary>
    public static readonly CornerRadius Pill = new(12);
    /// <summary>Round icon buttons.</summary>
    public static readonly CornerRadius Round = new(999);

    /// <summary>Header icon buttons: circles.</summary>
    public const double HeaderButton = 28;
    /// <summary>Print controls.</summary>
    public const double ControlHeight = 34;
    /// <summary>The printer beside the job.</summary>
    public const double ArtWidth = 92, ArtHeight = 110;
    /// <summary>The printer in the connection and setup cards.</summary>
    public const double SmallArtWidth = 70, SmallArtHeight = 84;
    /// <summary>The printer in the all-printers list.</summary>
    public const double RowArtWidth = 30, RowArtHeight = 36;
    /// <summary>Spool swatches in the filament strip.</summary>
    public const double Swatch = 34;

    /// <summary>Fluent's control motion: fast in, decelerating (167 ms) and the panel's entrance (200 ms).</summary>
    public static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(167);
    public static readonly TimeSpan Entrance = TimeSpan.FromMilliseconds(200);
}
