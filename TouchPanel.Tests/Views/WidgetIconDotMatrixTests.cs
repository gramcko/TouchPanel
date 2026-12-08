using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.Theme;
using TouchPanel.Views.Controls;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Nothing dot-matrix widget icons (user-requested addition): the theme flag selects the dotted
/// variant, all three icon kinds produce a non-empty pattern, the pattern cache is reused across
/// colour changes, size/icon changes re-sample, and the smooth path is pixel-identical when the flag
/// is absent or false.
/// </summary>
public sealed class WidgetIconDotMatrixTests
{
    [Fact]
    public async Task NothingTheme_EnablesTheDotLayerForAFilledBrandIcon()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (host, presenter) = Create(
                pathData: IconCatalog.PathDataFor("steam"),
                themeUri: "/TouchPanel;component/Theme/Themes/Nothing.xaml");

            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var dot = Assert.IsType<DotMatrixIcon>(presenter.FindName("DotMatrix"));

            return (
                Flag: presenter.DotIcons,
                DotVisibility: dot.Visibility,
                FilledVisibility: filled.Visibility,
                HasPattern: dot.Pattern is { Length: > 0 },
                AnyDot: dot.Pattern?.Any(covered => covered) == true,
                DotWidth: dot.Width,
                DotHeight: dot.Height);
        });

        Assert.True(result.Flag);
        Assert.Equal(Visibility.Visible, result.DotVisibility);
        Assert.Equal(Visibility.Collapsed, result.FilledVisibility);
        Assert.True(result.HasPattern);
        Assert.True(result.AnyDot);
        Assert.Equal(40d, result.DotWidth);
        Assert.Equal(40d, result.DotHeight);
    }

    [Mdl2FontFact]
    public async Task GlyphIcon_ProducesANonEmptyDotPattern()
    {
        using var sta = new StaThread();

        var pattern = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(glyph: IconCatalog.GlyphFor("power"));
            var glyph = Assert.IsType<TextBlock>(presenter.FindName("GlyphText"));
            var dot = Assert.IsType<DotMatrixIcon>(presenter.FindName("DotMatrix"));

            Assert.Equal(Visibility.Collapsed, glyph.Visibility);
            return dot.Pattern;
        });

        Assert.NotNull(pattern);
        Assert.Contains(true, pattern);
    }

    [Fact]
    public async Task FilledVector_ProducesANonEmptyDotPattern()
    {
        using var sta = new StaThread();

        var pattern = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(pathData: IconCatalog.PathDataFor("steam"));
            return presenter.DotMatrixForTest!.Pattern;
        });

        Assert.NotNull(pattern);
        Assert.Contains(true, pattern);
    }

    [Fact]
    public async Task StrokedVector_ProducesANonEmptyDotPattern()
    {
        using var sta = new StaThread();

        var pattern = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("headphones"),
                stroke: true,
                strokeUnits: IconCatalog.LineArtStrokeUnits);
            return presenter.DotMatrixForTest!.Pattern;
        });

        Assert.NotNull(pattern);
        Assert.Contains(true, pattern);
    }

    [Fact]
    public async Task DotPattern_CarriesCoverageScaledRadii()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("steam"),
                iconSize: 40);
            var dot = presenter.DotMatrixForTest!;
            var pattern = dot.Pattern!;
            var coverage = dot.Coverage!;

            var ratios = pattern
                .Select((covered, index) => covered ? DotPatternBuilder.DotRadiusRatio(coverage[index]) : 0d)
                .ToArray();

            return (
                PatternLength: pattern.Length,
                CoverageLength: coverage.Length,
                Drawn: dot.DrawnDotCount,
                Ratios: ratios,
                AnyPartial: pattern.Where((covered, index) => covered && coverage[index] < 0.95d).Any(),
                MaxCoverage: coverage.Max());
        });

        Assert.Equal(DotPatternBuilder.DefaultGridSize * DotPatternBuilder.DefaultGridSize, result.PatternLength);
        Assert.Equal(result.PatternLength, result.CoverageLength);
        Assert.True(result.Drawn > 0);
        Assert.True(result.Drawn <= 144);
        Assert.True(result.AnyPartial, "a dot-matrix icon should contain partially covered cells");
        Assert.True(result.MaxCoverage > 0.95, "a filled brand icon should have solid cells");
        Assert.All(
            result.Ratios.Where(ratio => ratio > 0d),
            ratio => Assert.InRange(ratio, DotPatternBuilder.MinDotRadiusRatio, DotPatternBuilder.MaxDotRadiusRatio));
    }

    [Fact]
    public async Task LineArtIcons_KeepTheirStrokesAtEveryWidgetSize()
    {
        using var sta = new StaThread();

        var results = await sta.InvokeAsync(() =>
            new[] { "headphones", "headphonesMuted" }
                .SelectMany(id => new double[] { 20, 24, 32, 40 }
                    .Select(iconSize =>
                    {
                        var (_, presenter) = Create(
                            pathData: IconCatalog.PathDataFor(id),
                            stroke: true,
                            strokeUnits: IconCatalog.LineArtStrokeUnits,
                            iconSize: iconSize);
                        var dot = presenter.DotMatrixForTest!;
                        return (id, iconSize, Pattern: dot.Pattern!, Drawn: dot.DrawnDotCount);
                    }))
                .ToArray());

        AssertPatternsKeepTheirShape(results);
    }

    [Mdl2FontFact]
    public async Task ThinGlyphIcons_KeepTheirStrokesAtEveryWidgetSize()
    {
        using var sta = new StaThread();

        var results = await sta.InvokeAsync(() =>
            new[] { "microphone", "microphoneOff" }
                .SelectMany(id => new double[] { 20, 24, 32, 40 }
                    .Select(iconSize =>
                    {
                        var (_, presenter) = Create(glyph: IconCatalog.GlyphFor(id), iconSize: iconSize);
                        var dot = presenter.DotMatrixForTest!;
                        return (id, iconSize, Pattern: dot.Pattern!, Drawn: dot.DrawnDotCount);
                    }))
                .ToArray());

        AssertPatternsKeepTheirShape(results);
    }

    private static void AssertPatternsKeepTheirShape(
        (string Id, double IconSize, bool[] Pattern, int Drawn)[] results)
    {
        foreach (var (id, iconSize, pattern, drawn) in results)
        {
            Assert.Equal(DotPatternBuilder.DefaultGridSize * DotPatternBuilder.DefaultGridSize, pattern.Length);

            var columns = new HashSet<int>();
            var rows = new HashSet<int>();
            for (var index = 0; index < pattern.Length; index++)
            {
                if (!pattern[index])
                {
                    continue;
                }

                rows.Add(index / DotPatternBuilder.DefaultGridSize);
                columns.Add(index % DotPatternBuilder.DefaultGridSize);
            }

            Assert.True(drawn >= 8, $"{id} at {iconSize} DIP lost most of its strokes");
            Assert.True(rows.Count >= 6, $"{id} at {iconSize} DIP lost whole rows");
            Assert.True(columns.Count >= 3, $"{id} at {iconSize} DIP lost whole columns");
        }
    }

    [Fact]
    public async Task ColourChange_RepaintsWithoutReSamplingTheIcon()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (host, presenter) = Create(
                pathData: "M0,0 H24 V24 H0 Z",
                foreground: Brushes.Red);
            var dot = presenter.DotMatrixForTest!;
            var firstPattern = dot.Pattern;
            var firstSampleCount = presenter.DotPatternSampleCount;

            var redPixel = CenterPixel(host);

            presenter.Foreground = Brushes.Blue;
            presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            host.UpdateLayout();
            var bluePixel = CenterPixel(host);

            return (
                firstSampleCount,
                AfterColour: presenter.DotPatternSampleCount,
                SamePattern: ReferenceEquals(firstPattern, dot.Pattern),
                Red: redPixel,
                Blue: bluePixel);
        });

        Assert.Equal(1, result.firstSampleCount);
        Assert.Equal(1, result.AfterColour);
        Assert.True(result.SamePattern);
        Assert.True(result.Red.R > 200 && result.Red.B < 60, $"Expected a red dot, got {result.Red}.");
        Assert.True(result.Blue.B > 200 && result.Blue.R < 60, $"Expected a blue dot, got {result.Blue}.");
    }

    [Fact]
    public async Task ReenablingTheFlag_ReusesTheCachedPattern()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(pathData: IconCatalog.PathDataFor("steam"));
            var pattern = presenter.DotMatrixForTest!.Pattern;
            var firstCount = presenter.DotPatternSampleCount;

            presenter.DotIcons = false;
            var hiddenPattern = presenter.DotMatrixForTest!.Pattern;
            presenter.DotIcons = true;

            return (
                firstCount,
                After: presenter.DotPatternSampleCount,
                Same: ReferenceEquals(pattern, presenter.DotMatrixForTest!.Pattern),
                HiddenPatternWasCleared: hiddenPattern is null);
        });

        Assert.Equal(1, result.firstCount);
        Assert.Equal(1, result.After);
        Assert.True(result.Same);
        Assert.True(result.HiddenPatternWasCleared);
    }

    [Fact]
    public async Task SizeAndIconChanges_InvalidateTheCachedPattern()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(pathData: IconCatalog.PathDataFor("steam"));
            var first = presenter.DotMatrixForTest!.Pattern;
            var firstCount = presenter.DotPatternSampleCount;

            presenter.IconSize = 48;
            var second = presenter.DotMatrixForTest!.Pattern;
            var secondCount = presenter.DotPatternSampleCount;

            presenter.PathData = IconCatalog.PathDataFor("discord");
            var third = presenter.DotMatrixForTest!.Pattern;
            var thirdCount = presenter.DotPatternSampleCount;

            return (
                firstCount,
                secondCount,
                thirdCount,
                SameSizePattern: ReferenceEquals(first, second),
                SameIconPattern: ReferenceEquals(second, third));
        });

        Assert.Equal(1, result.firstCount);
        Assert.Equal(2, result.secondCount);
        Assert.Equal(3, result.thirdCount);
        Assert.False(result.SameSizePattern);
        Assert.False(result.SameIconPattern);
    }

    [Fact]
    public async Task MissingOrFalseFlag_KeepsTheSmoothRendering()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(pathData: IconCatalog.PathDataFor("steam"), themeUri: null);
            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var dot = presenter.DotMatrixForTest!;

            return (
                Flag: presenter.DotIcons,
                DotVisibility: dot.Visibility,
                DotPattern: dot.Pattern,
                FilledVisibility: filled.Visibility);
        });

        Assert.False(result.Flag);
        Assert.Equal(Visibility.Collapsed, result.DotVisibility);
        Assert.Null(result.DotPattern);
        Assert.Equal(Visibility.Visible, result.FilledVisibility);
    }

    [Theory]
    [InlineData(ThemeIds.Dark)]
    [InlineData(ThemeIds.Light)]
    [InlineData(ThemeIds.HighContrast)]
    [InlineData(ThemeIds.Midnight)]
    [InlineData(ThemeIds.Nord)]
    [InlineData(ThemeIds.Oled)]
    public async Task SystemThemes_RenderTheOldSmoothPath(string themeId)
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            Assert.True(ThemeIds.TryGetResourceUri(themeId, out var uri));
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("steam"),
                themeUri: uri.OriginalString);
            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var dot = presenter.DotMatrixForTest!;

            return (presenter.DotIcons, Dot: dot.Visibility, Filled: filled.Visibility);
        });

        Assert.False(result.DotIcons);
        Assert.Equal(Visibility.Collapsed, result.Dot);
        Assert.Equal(Visibility.Visible, result.Filled);
    }

    [Fact]
    public async Task Unload_ClearsThePatternCache()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(pathData: IconCatalog.PathDataFor("steam"));
            var before = presenter.DotPatternCacheCount;

            presenter.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));

            return (before, after: presenter.DotPatternCacheCount, pattern: presenter.DotMatrixForTest!.Pattern);
        });

        Assert.Equal(1, result.before);
        Assert.Equal(0, result.after);
        Assert.Null(result.pattern);
    }

    private static (Grid Host, WidgetIconPresenter Presenter) Create(
        string? glyph = null,
        string? pathData = null,
        bool stroke = false,
        double strokeUnits = 0d,
        string? themeUri = "/TouchPanel;component/Theme/Themes/Nothing.xaml",
        Brush? foreground = null,
        double iconSize = 40)
    {
        var host = new Grid { Width = 60, Height = 60 };
        if (themeUri is not null)
        {
            host.Resources.MergedDictionaries.Add(Assert.IsType<ResourceDictionary>(
                Application.LoadComponent(new Uri(themeUri, UriKind.Relative))));
        }

        var presenter = new WidgetIconPresenter
        {
            Glyph = glyph,
            PathData = pathData,
            Stroke = stroke,
            StrokeUnits = strokeUnits,
            IconSize = iconSize,
            Foreground = foreground ?? Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        host.Children.Add(presenter);
        host.Measure(new Size(60, 60));
        host.Arrange(new Rect(0, 0, 60, 60));
        host.UpdateLayout();
        presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        host.UpdateLayout();
        return (host, presenter);
    }

    private static Color CenterPixel(Grid host)
    {
        var width = (int)host.Width;
        var height = (int)host.Height;
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(host);

        var stride = width * 4;
        var pixels = new byte[height * stride];
        bitmap.CopyPixels(pixels, stride, 0);

        var index = ((height / 2) * stride) + ((width / 2) * 4);
        return Color.FromArgb(pixels[index + 3], pixels[index + 2], pixels[index + 1], pixels[index]);
    }
}
