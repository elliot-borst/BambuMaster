using BambuMaster.Core.App;

namespace BambuMaster.Core.Tests;

/// <summary>Settings → Appearance: the saved values read back, unknown ones fall back to the defaults, and the accent
/// reads in both themes.</summary>
public class AppearanceTests
{
    [Fact]
    public void ModesRoundTrip()
    {
        foreach (var mode in Enum.GetValues<AppearanceMode>()) Assert.Equal(mode, Appearance.ParseMode(mode.RawValue()));
        Assert.Equal("system", AppearanceMode.System.RawValue());
        Assert.Equal("light", AppearanceMode.Light.RawValue());
        Assert.Equal("dark", AppearanceMode.Dark.RawValue());
    }

    /// <summary>A missing key, a typo, another case or an unknown name fall back to the defaults.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Dark")]
    [InlineData("classic")]
    [InlineData("liquid")]
    public void UnknownValuesAreTheDefaults(string? raw)
    {
        Assert.Equal(AppearanceMode.System, Appearance.ParseMode(raw));
    }

    /// <summary>WCAG AA (4.5:1) in both themes: text on an accent fill, and accent-coloured text on a card.</summary>
    [Theory]
    [InlineData(true, 0x141A2Bu)]
    [InlineData(false, 0xFFFFFFu)]
    public void TheAccentReads(bool dark, uint card)
    {
        var fill = Appearance.Accent.Fill(dark);
        Assert.Equal(dark, Appearance.Accent.DarkTextOn(dark));
        Assert.True(Appearance.Contrast(fill, dark ? 0x000000u : 0xFFFFFFu) >= 4.5);
        Assert.True(Appearance.Contrast(fill, card) >= 4.5);
    }

    [Fact]
    public void ContrastIsWcags()
    {
        Assert.Equal(21, Appearance.Contrast(0x000000, 0xFFFFFF), 3);
        Assert.Equal(1, Appearance.Contrast(0x777777, 0x777777), 3);
        Assert.True(Appearance.PrefersDarkText(0xFFFF00));
        Assert.False(Appearance.PrefersDarkText(0x0000FF));
    }
}
