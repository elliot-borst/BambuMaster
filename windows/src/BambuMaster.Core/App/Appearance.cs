namespace BambuMaster.Core.App;

/// <summary>Light or dark (Settings → Appearance → Mode): Windows' "Choose your app mode", or always one of them.
/// High contrast wins over all three.</summary>
public enum AppearanceMode { System, Light, Dark }

/// <summary>An accent's shades, as <c>0xRRGGBB</c>: <see cref="Bright"/> for the dark theme, dots and tints; <see cref="Deep"/>
/// for fills and text in the light theme.</summary>
public readonly record struct AccentShades(uint Bright, uint Deep)
{
    /// <summary>The fill of accent buttons, switches and radios in this theme (Fluent: AccentLight2 on dark, AccentDark1
    /// on light).</summary>
    public uint Fill(bool dark) => dark ? Bright : Deep;

    /// <summary>Text on <see cref="Fill"/> is black (else white), whichever reads better (Fluent's TextOnAccent).</summary>
    public bool DarkTextOn(bool dark) => Appearance.PrefersDarkText(Fill(dark));
}

/// <summary>Settings → Appearance: the mode as saved, its titles, and the app's accent.</summary>
public static class Appearance
{
    public static string RawValue(this AppearanceMode mode) => mode switch
    {
        AppearanceMode.Light => "light", AppearanceMode.Dark => "dark", _ => "system",
    };

    /// <summary>Unknown or missing values follow Windows.</summary>
    public static AppearanceMode ParseMode(string? raw) => raw switch
    {
        "light" => AppearanceMode.Light, "dark" => AppearanceMode.Dark, _ => AppearanceMode.System,
    };

    public static string Title(this AppearanceMode mode) => mode switch
    {
        AppearanceMode.Light => Loc.T("Always Light"),
        AppearanceMode.Dark => Loc.T("Always Dark"),
        _ => Loc.T("Follow Windows"),
    };

    /// <summary>The app's one accent (DESIGN.md): the blue between the gradient's cyan and violet, bright on dark and deep
    /// on light.</summary>
    public static readonly AccentShades Accent = new(0x79B0FF, 0x2F5FC4);

    /// <summary><paramref name="from"/> moved <paramref name="amount"/> (0–1) of the way to <paramref name="to"/>.</summary>
    public static uint Mix(uint from, uint to, double amount)
    {
        uint Channel(int shift)
        {
            double a = from >> shift & 0xFF, b = to >> shift & 0xFF;
            return (uint)Math.Round(a + (b - a) * Math.Clamp(amount, 0, 1)) << shift;
        }
        return Channel(16) | Channel(8) | Channel(0);
    }

    /// <summary>WCAG's relative luminance of an <c>0xRRGGBB</c> colour, 0 (black) to 1 (white).</summary>
    public static double Luminance(uint rgb)
    {
        static double Linear(uint c)
        {
            var s = c / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(rgb >> 16 & 0xFF) + 0.7152 * Linear(rgb >> 8 & 0xFF) + 0.0722 * Linear(rgb & 0xFF);
    }

    /// <summary>WCAG's contrast ratio between two colours, 1 to 21.</summary>
    public static double Contrast(uint a, uint b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>Black text reads better than white on <paramref name="fill"/>.</summary>
    public static bool PrefersDarkText(uint fill) => Contrast(fill, 0x000000) >= Contrast(fill, 0xFFFFFF);
}
