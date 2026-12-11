using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.Views.Controls;

namespace TouchPanel.Tests.Views;

/// <summary>
/// The <c>dots</c> style pack at the presenter level (user-requested addition): dots render in any
/// theme through <see cref="WidgetIconPresenter.IconUseDots"/>, Nothing keeps its theme flag, the
/// smooth path is used when neither is set, and the sampler cache includes the dot flags.
/// </summary>
public sealed class DotsIconPackPresenterTests
{
    [Theory]
    [InlineData("/TouchPanel;component/Theme/Themes/Dark.xaml")]
    [InlineData("/TouchPanel;component/Theme/Themes/Light.xaml")]
    public async Task DotsPack_EnablesDotsInEverySystemTheme(string themeUri)
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("steam"),
                themeUri: themeUri,
                iconUseDots: true);
            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var dot = Assert.IsType<DotMatrixIcon>(presenter.FindName("DotMatrix"));

            return (
                ThemeFlag: presenter.DotIcons,
                PackFlag: presenter.IconUseDots,
                DotVisibility: dot.Visibility,
                FilledVisibility: filled.Visibility,
                HasPattern: dot.Pattern is { Length: > 0 },
                AnyDot: dot.Pattern?.Any(covered => covered) == true);
        });

        Assert.False(result.ThemeFlag);
        Assert.True(result.PackFlag);
        Assert.Equal(Visibility.Visible, result.DotVisibility);
        Assert.Equal(Visibility.Collapsed, result.FilledVisibility);
        Assert.True(result.HasPattern);
        Assert.True(result.AnyDot);
    }

    [Fact]
    public async Task NothingTheme_EnablesDotsRegardlessOfThePackFlag()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("discord"),
                themeUri: "/TouchPanel;component/Theme/Themes/Nothing.xaml",
                iconUseDots: false);
            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var dot = Assert.IsType<DotMatrixIcon>(presenter.FindName("DotMatrix"));

            return (
                DotIcons: presenter.DotIcons,
                PackFlag: presenter.IconUseDots,
                DotVisibility: dot.Visibility,
                FilledVisibility: filled.Visibility,
                dot.Pattern);
        });

        Assert.True(result.DotIcons);
        Assert.False(result.PackFlag);
        Assert.Equal(Visibility.Visible, result.DotVisibility);
        Assert.Equal(Visibility.Collapsed, result.FilledVisibility);
        Assert.NotNull(result.Pattern);
    }

    [Fact]
    public async Task NeitherFlag_UsesTheSmoothPath()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("steam"),
                themeUri: "/TouchPanel;component/Theme/Themes/Dark.xaml",
                iconUseDots: false);
            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var dot = Assert.IsType<DotMatrixIcon>(presenter.FindName("DotMatrix"));

            return (dot.Visibility, dot.Pattern, filled.Visibility);
        });

        Assert.Equal(Visibility.Collapsed, result.Item1);
        Assert.Null(result.Item2);
        Assert.Equal(Visibility.Visible, result.Item3);
    }

    [Fact]
    public async Task CacheKey_IncludesTheDotFlags()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            // Theme flag only (Nothing): first sample.
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("steam"),
                themeUri: "/TouchPanel;component/Theme/Themes/Nothing.xaml",
                iconUseDots: false);
            var first = presenter.DotMatrixForTest!.Pattern;
            var firstCount = presenter.DotPatternSampleCount;

            // Adding the pack flag changes the key even though dots remain enabled.
            presenter.IconUseDots = true;
            var packPattern = presenter.DotMatrixForTest!.Pattern;
            var packCount = presenter.DotPatternSampleCount;

            // Returning to the theme-only entry reuses it (no third sample), and switching back to
            // the pack entry reuses that one too.
            presenter.IconUseDots = false;
            var themePattern = presenter.DotMatrixForTest!.Pattern;
            presenter.IconUseDots = true;

            return (
                firstCount,
                packCount,
                After: presenter.DotPatternSampleCount,
                SameFirst: ReferenceEquals(first, packPattern),
                SameTheme: ReferenceEquals(first, themePattern),
                SamePack: ReferenceEquals(packPattern, presenter.DotMatrixForTest!.Pattern));
        });

        Assert.Equal(1, result.firstCount);
        Assert.Equal(2, result.packCount);
        Assert.Equal(2, result.After);
        Assert.False(result.SameFirst);
        Assert.True(result.SameTheme);
        Assert.True(result.SamePack);
    }

    [Fact]
    public async Task OutlinePresentation_StillAppliesWhileDotsAreEnabled()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("steam"),
                themeUri: "/TouchPanel;component/Theme/Themes/Dark.xaml",
                iconUseDots: true);
            presenter.IsOutline = true;

            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var stroked = Assert.IsType<Path>(presenter.FindName("StrokePath"));
            var dot = Assert.IsType<DotMatrixIcon>(presenter.FindName("DotMatrix"));

            return (
                presenter.IconUseDots,
                presenter.IsOutline,
                DotVisibility: dot.Visibility,
                FilledVisibility: filled.Visibility,
                StrokeVisibility: stroked.Visibility,
                AnyDot: dot.Pattern?.Any(covered => covered) == true);
        });

        Assert.True(result.IconUseDots);
        Assert.True(result.IsOutline);
        Assert.Equal(Visibility.Visible, result.DotVisibility);
        Assert.Equal(Visibility.Collapsed, result.FilledVisibility);
        Assert.Equal(Visibility.Collapsed, result.StrokeVisibility);
        Assert.True(result.AnyDot);
    }

    [Fact]
    public async Task MutedPresentation_StillAppliesWhileDotsAreEnabled()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = Create(
                pathData: IconCatalog.PathDataFor("discord"),
                themeUri: "/TouchPanel;component/Theme/Themes/Dark.xaml",
                iconUseDots: true);
            presenter.IconOpacity = IconPackPresentation.DuotoneOpacity;

            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var dot = Assert.IsType<DotMatrixIcon>(presenter.FindName("DotMatrix"));

            return (filled.Opacity, dot.Visibility, AnyDot: dot.Pattern?.Any(covered => covered) == true);
        });

        Assert.Equal(IconPackPresentation.DuotoneOpacity, result.Opacity, precision: 3);
        Assert.Equal(Visibility.Visible, result.Visibility);
        Assert.True(result.AnyDot);
    }

    private static (Grid Host, WidgetIconPresenter Presenter) Create(
        string? pathData,
        string themeUri,
        bool iconUseDots,
        double iconSize = 40)
    {
        var host = new Grid { Width = 60, Height = 60 };
        host.Resources.MergedDictionaries.Add(Assert.IsType<ResourceDictionary>(
            Application.LoadComponent(new Uri(themeUri, UriKind.Relative))));

        var presenter = new WidgetIconPresenter
        {
            PathData = pathData,
            IconSize = iconSize,
            IconUseDots = iconUseDots,
            Foreground = Brushes.Black,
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
}
