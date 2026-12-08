using TouchPanel.Config;
using TouchPanel.Theme;

namespace TouchPanel.Tests.Theme;

/// <summary>
/// Per-theme appearance-default table (M5-RF-540): every built-in theme defines in-bounds values
/// (colors, font size, opacity), dark reproduces the delivered palette, and an unknown/missing theme
/// falls back to dark.
/// </summary>
public sealed class ThemeAppearanceDefaultsTests
{
    [Theory]
    [InlineData(ThemeIds.Dark)]
    [InlineData(ThemeIds.Light)]
    [InlineData(ThemeIds.HighContrast)]
    [InlineData(ThemeIds.Midnight)]
    [InlineData(ThemeIds.Nord)]
    [InlineData(ThemeIds.Oled)]
    [InlineData(ThemeIds.Nothing)]
    [InlineData(ThemeIds.NothingLight)]
    public void EveryTheme_HasInBoundsValues(string themeId)
    {
        var defaults = ThemeAppearanceDefaults.For(themeId);

        Assert.True(WidgetAppearance.IsValidColor(defaults.Foreground));
        Assert.True(WidgetAppearance.IsValidColor(defaults.Background));
        Assert.True(WidgetAppearance.IsValidColor(defaults.Accent));

        Assert.Equal(defaults.FontSize, WidgetAppearance.NormalizeFontSize(defaults.FontSize));
        Assert.InRange(defaults.FontSize, WidgetAppearance.MinFontSize, WidgetAppearance.MaxFontSize);
        Assert.InRange(defaults.Opacity, WidgetAppearance.MinOpacity, WidgetAppearance.MaxOpacity);
    }

    [Fact]
    public void Dark_ReproducesTheDeliveredPalette()
    {
        var dark = ThemeAppearanceDefaults.For(ThemeIds.Dark);

        Assert.Equal("#EDEDED", dark.Foreground);
        Assert.Equal("#2A2A30", dark.Background);
        Assert.Equal("#3D7EFF", dark.Accent);
    }

    [Fact]
    public void HighContrast_PrefersLargerType()
    {
        Assert.True(
            ThemeAppearanceDefaults.For(ThemeIds.HighContrast).FontSize
            >= ThemeAppearanceDefaults.For(ThemeIds.Dark).FontSize);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("solarized")]
    public void UnknownTheme_FallsBackToDark(string? themeId)
    {
        Assert.Equal(ThemeAppearanceDefaults.Dark, ThemeAppearanceDefaults.For(themeId));
    }

    [Fact]
    public void EveryBuiltInTheme_HasADefinedEntry()
    {
        foreach (var themeId in ThemeIds.All)
        {
            Assert.True(ThemeAppearanceDefaults.TryGet(themeId, out var defaults));
            Assert.NotNull(defaults);
        }
    }

    [Theory]
    [InlineData(ThemeIds.Midnight)]
    [InlineData(ThemeIds.Nord)]
    [InlineData(ThemeIds.Oled)]
    [InlineData(ThemeIds.Nothing)]
    [InlineData(ThemeIds.NothingLight)]
    public void NewThemes_ProvideTheirOwnDefaults_NotTheDarkValues(string themeId)
    {
        var defaults = ThemeAppearanceDefaults.For(themeId);
        var dark = ThemeAppearanceDefaults.For(ThemeIds.Dark);

        Assert.NotEqual(dark.Foreground, defaults.Foreground);
        Assert.NotEqual(dark.Background, defaults.Background);
        Assert.NotEqual(dark.Accent, defaults.Accent);
        Assert.NotEqual(ThemeAppearanceDefaults.Dark, defaults);
    }

    [Fact]
    public void NothingThemes_UseTheirPalettePanelColorsAndTheSingleRedAccent()
    {
        var dark = ThemeAppearanceDefaults.For(ThemeIds.Nothing);
        Assert.Equal("#F2F2F2", dark.Foreground);
        Assert.Equal("#000000", dark.Background);
        Assert.Equal("#D71921", dark.Accent);
        Assert.Equal(15, dark.FontSize);
        Assert.Equal(1.0, dark.Opacity);

        var light = ThemeAppearanceDefaults.For(ThemeIds.NothingLight);
        Assert.Equal("#111111", light.Foreground);
        Assert.Equal("#F4F4F0", light.Background);
        Assert.Equal("#D71921", light.Accent);
        Assert.Equal(15, light.FontSize);
        Assert.Equal(1.0, light.Opacity);
    }
}
