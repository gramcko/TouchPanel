using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TouchPanel.Tests.TestSupport;
using TouchPanel.Theme;

namespace TouchPanel.Tests.Theme;

/// <summary>
/// Bundled OFL typography coverage: every font file is embedded and WPF can load it by the real
/// family name (asserted through <see cref="GlyphTypeface.FamilyNames"/>), every theme dictionary
/// carries the four theme-scoped font keys (including <c>DotFontFamily</c>), and the Nothing themes
/// point at the bundled families while the six system themes keep Segoe UI.
/// </summary>
public sealed class BundledFontTests
{
    private const string FontFolder = "pack://application:,,,/TouchPanel;component/Fonts/";

    public static TheoryData<string, string, string> FontFiles => new()
    {
        { "SpaceGrotesk-Regular.ttf", "Space Grotesk", "Normal" },
        { "SpaceGrotesk-Medium.ttf", "Space Grotesk", "Medium" },
        { "SpaceGrotesk-Bold.ttf", "Space Grotesk", "Bold" },
        { "SpaceMono-Regular.ttf", "Space Mono", "Normal" },
        { "SpaceMono-Bold.ttf", "Space Mono", "Bold" },
        { "DotoRounded.ttf", "Doto Rounded", "Normal" },
    };

    [Theory]
    [MemberData(nameof(FontFiles))]
    public async Task FontResource_IsEmbeddedAndLoadsUnderItsRealFamilyName(
        string fileName,
        string expectedFamily,
        string expectedWeight)
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var uri = new Uri(FontFolder + fileName, UriKind.Absolute);

            var resource = Application.GetResourceStream(uri);
            Assert.NotNull(resource);
            using (var stream = resource!.Stream)
            {
                Assert.True(stream.Length > 0, $"Font resource '{fileName}' is empty.");
            }

            var glyph = new GlyphTypeface(uri);
            Assert.Contains(expectedFamily, glyph.FamilyNames.Values);
            Assert.Equal(ParseWeight(expectedWeight), glyph.Weight);
        });
    }

    [Theory]
    [InlineData("Space Grotesk", "SpaceGrotesk-Regular.ttf", "SpaceGrotesk-Medium.ttf", "SpaceGrotesk-Bold.ttf")]
    [InlineData("Space Mono", "SpaceMono-Regular.ttf", "SpaceMono-Bold.ttf")]
    [InlineData("Doto Rounded", "DotoRounded.ttf")]
    public async Task PackFamily_ResolvesEveryBundledFace(string familyName, params string[] files)
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var family = new FontFamily(FontFolder + "#" + familyName);
            var typefaces = family.GetTypefaces();
            Assert.NotEmpty(typefaces);

            // Each static instance/file must also load as its own GlyphTypeface under the real
            // family name; this is the authoritative weight/face check (WPF's directory family
            // intentionally reports a synthesized weight set, so it is not used for face lookup).
            foreach (var file in files)
            {
                var glyph = new GlyphTypeface(new Uri(FontFolder + file, UriKind.Absolute));
                Assert.Contains(familyName, glyph.FamilyNames.Values);
            }
        });
    }

    [Theory]
    [InlineData("Space Grotesk", "Normal")]
    [InlineData("Space Grotesk", "Medium")]
    [InlineData("Space Mono", "Normal")]
    [InlineData("Doto Rounded", "Normal")]
    public async Task BundledFamily_RendersVisibleGlyphs(string familyName, string weightName)
    {
        using var sta = new StaThread();
        var weight = ParseWeight(weightName);

        var darkPixels = await sta.InvokeAsync(() =>
            RenderDarkPixels(new FontFamily(FontFolder + "#" + familyName), weight, "12:45 Aa"));

        Assert.True(darkPixels > 100, $"'{familyName}' ({weight}) rendered {darkPixels} glyph pixels.");
    }

    [Fact]
    public async Task DotoRounded_IsTheOnlyDotoFamily_AndTheOldVariableFileIsGone()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var glyph = new GlyphTypeface(new Uri(FontFolder + "DotoRounded.ttf", UriKind.Absolute));
            Assert.Contains("Doto Rounded", glyph.FamilyNames.Values);
            Assert.DoesNotContain("Doto", glyph.FamilyNames.Values);

            // The old default-roundness variable file must no longer be embedded.
            Assert.Throws<IOException>(() =>
                Application.GetResourceStream(new Uri(FontFolder + "Doto.ttf", UriKind.Absolute)));
        });
    }

    [Fact]
    public async Task SpaceGrotesk_RegularAndMediumAreDistinctStaticInstances()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var regular = new GlyphTypeface(new Uri(FontFolder + "SpaceGrotesk-Regular.ttf", UriKind.Absolute));
            var medium = new GlyphTypeface(new Uri(FontFolder + "SpaceGrotesk-Medium.ttf", UriKind.Absolute));
            var family = new FontFamily(FontFolder + "#Space Grotesk");
            return (
                RegularWeight: regular.Weight,
                MediumWeight: medium.Weight,
                RegularUri: regular.FontUri,
                MediumUri: medium.FontUri,
                RegularWidth: Measure(family, FontWeights.Normal),
                MediumWidth: Measure(family, FontWeights.Medium));
        });

        Assert.Equal(FontWeights.Normal, result.RegularWeight);
        Assert.Equal(FontWeights.Medium, result.MediumWeight);
        Assert.NotEqual(result.RegularUri, result.MediumUri);
        Assert.NotEqual(result.RegularWidth, result.MediumWidth);
    }

    [Fact]
    public async Task EveryThemeAndTheDefaultSource_DefineTheThreeFontKeys()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var sources = ThemeIds.All
                .Select(LoadTheme)
                .Append(Load("/TouchPanel;component/Theme/Colors.xaml"))
                .ToArray();

            foreach (var theme in sources)
            {
                foreach (var key in new[] { "PanelFontFamily", "MonoFontFamily", "DisplayFontFamily", "DotFontFamily" })
                {
                    var value = Resolve(theme, key);
                    Assert.IsType<FontFamily>(value);
                }
            }
        });
    }

    [Fact]
    public async Task NothingThemes_UseTheBundledFamilies_SystemThemesKeepSegoeUi()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            foreach (var themeId in ThemeIds.All.Where(id => id is not (ThemeIds.Nothing or ThemeIds.NothingLight)))
            {
                var theme = LoadTheme(themeId);
                Assert.Equal("Segoe UI", FontOf(theme, "PanelFontFamily").Source);
                Assert.Equal("Segoe UI", FontOf(theme, "MonoFontFamily").Source);
                Assert.Equal("Segoe UI", FontOf(theme, "DisplayFontFamily").Source);
                Assert.Equal("Segoe UI", FontOf(theme, "DotFontFamily").Source);
            }

            foreach (var themeId in new[] { ThemeIds.Nothing, ThemeIds.NothingLight })
            {
                var theme = LoadTheme(themeId);
                Assert.Contains("#Space Grotesk", FontOf(theme, "PanelFontFamily").Source, StringComparison.Ordinal);
                Assert.Contains("#Space Mono", FontOf(theme, "MonoFontFamily").Source, StringComparison.Ordinal);
                Assert.Contains("#Doto Rounded", FontOf(theme, "DisplayFontFamily").Source, StringComparison.Ordinal);
                Assert.Contains("#Doto Rounded", FontOf(theme, "DotFontFamily").Source, StringComparison.Ordinal);
            }
        });
    }

    [Fact]
    public async Task MissingFontKey_DegradesToTheDefaultFontWithoutThrowing()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var text = new TextBlock { Text = "fallback" };
            text.SetResourceReference(TextBlock.FontFamilyProperty, "ThisFontKeyDoesNotExist");
            text.Measure(new Size(200, 40));
            text.Arrange(new Rect(0, 0, 200, 40));

            Assert.NotNull(text.FontFamily);
            Assert.Equal(SystemFonts.MessageFontFamily.Source, text.FontFamily.Source);
        });
    }

    private static double Measure(FontFamily family, FontWeight weight) =>
        new FormattedText(
            "12:45 Aa",
            System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal),
            40,
            Brushes.Black,
            96).WidthIncludingTrailingWhitespace;

    private static int RenderDarkPixels(FontFamily family, FontWeight weight, string text)
    {
        const int width = 360;
        const int height = 90;

        var block = new TextBlock
        {
            Text = text,
            FontFamily = family,
            FontWeight = weight,
            FontSize = 40,
            Foreground = Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var host = new Grid
        {
            Width = width,
            Height = height,
            Background = Brushes.White,
        };
        host.Children.Add(block);

        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(host);

        var stride = width * 4;
        var pixels = new byte[height * stride];
        bitmap.CopyPixels(pixels, stride, 0);

        var dark = 0;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i] < 128 && pixels[i + 1] < 128 && pixels[i + 2] < 128)
            {
                dark++;
            }
        }

        return dark;
    }

    private static ResourceDictionary LoadTheme(string themeId)
    {
        Assert.True(ThemeIds.TryGetResourceUri(themeId, out var uri));
        return Load(uri.OriginalString);
    }

    private static ResourceDictionary Load(string componentUri) =>
        Assert.IsType<ResourceDictionary>(Application.LoadComponent(new Uri(componentUri, UriKind.Relative)));

    private static object? Resolve(ResourceDictionary dictionary, object key)
    {
        if (dictionary.Contains(key))
        {
            return dictionary[key];
        }

        foreach (var merged in dictionary.MergedDictionaries)
        {
            if (Resolve(merged, key) is { } value)
            {
                return value;
            }
        }

        return null;
    }

    private static FontFamily FontOf(ResourceDictionary dictionary, string key) =>
        Assert.IsType<FontFamily>(Resolve(dictionary, key));

    private static FontWeight ParseWeight(string name) => name switch
    {
        "Normal" => FontWeights.Normal,
        "Medium" => FontWeights.Medium,
        "Bold" => FontWeights.Bold,
        "Black" => FontWeights.Black,
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };
}
