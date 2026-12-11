using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Services.Appearance;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels;
using TouchPanel.Views.Controls;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Real-presentation coverage for pack-aware vector icons (user-requested fix): the presenter applies
/// the resolved outline/opacity style, the widget template binds it through BAML, and the Nothing
/// dot-matrix sampler caches by presentation so dots change with the pack too.
/// </summary>
public sealed class WidgetIconPackPresenterTests
{
    [Fact]
    public async Task OutlinePresentation_DrawsTheBrandSilhouetteAsAStrokedPath()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var presenter = new WidgetIconPresenter
            {
                PathData = IconCatalog.PathDataFor("steam"),
                IsOutline = true,
                IconSize = 40,
                Foreground = Brushes.Red,
            };

            var host = new Grid { Width = 60, Height = 60 };
            host.Children.Add(presenter);
            host.Measure(new Size(60, 60));
            host.Arrange(new Rect(0, 0, 60, 60));
            host.UpdateLayout();

            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var stroked = Assert.IsType<Path>(presenter.FindName("StrokePath"));

            return (
                FilledVisibility: filled.Visibility,
                StrokeVisibility: stroked.Visibility,
                StrokeFill: stroked.Fill,
                StrokeBrush: (stroked.Stroke as SolidColorBrush)?.Color,
                StrokeThickness: stroked.StrokeThickness,
                StartCap: stroked.StrokeStartLineCap,
                EndCap: stroked.StrokeEndLineCap,
                Join: stroked.StrokeLineJoin,
                HasGeometry: stroked.Data is not null);
        });

        Assert.Equal(Visibility.Collapsed, result.FilledVisibility);
        Assert.Equal(Visibility.Visible, result.StrokeVisibility);
        Assert.Null(result.StrokeFill);
        Assert.Equal(Colors.Red, result.StrokeBrush);
        Assert.Equal(40 * (IconPackPresentation.OutlineStrokeUnits / 24d), result.StrokeThickness, precision: 4);
        Assert.Equal(PenLineCap.Round, result.StartCap);
        Assert.Equal(PenLineCap.Round, result.EndCap);
        Assert.Equal(PenLineJoin.Round, result.Join);
        Assert.True(result.HasGeometry);
    }

    [Fact]
    public async Task DuotonePresentation_MutesTheSmoothVector()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var presenter = new WidgetIconPresenter
            {
                PathData = IconCatalog.PathDataFor("discord"),
                IconOpacity = IconPackPresentation.DuotoneOpacity,
                IconSize = 40,
                Foreground = Brushes.Red,
            };

            presenter.Measure(new Size(60, 60));
            presenter.Arrange(new Rect(0, 0, 60, 60));
            presenter.UpdateLayout();

            var filled = Assert.IsType<Path>(presenter.FindName("VectorPath"));
            var stroked = Assert.IsType<Path>(presenter.FindName("StrokePath"));
            var glyph = Assert.IsType<TextBlock>(presenter.FindName("GlyphText"));

            return (
                FilledVisibility: filled.Visibility,
                FilledOpacity: filled.Opacity,
                StrokeVisibility: stroked.Visibility,
                GlyphOpacity: glyph.Opacity);
        });

        Assert.Equal(Visibility.Visible, result.FilledVisibility);
        Assert.Equal(IconPackPresentation.DuotoneOpacity, result.FilledOpacity, precision: 3);
        Assert.Equal(Visibility.Collapsed, result.StrokeVisibility);
        Assert.Equal(IconPackPresentation.DuotoneOpacity, result.GlyphOpacity, precision: 3);
    }

    [Fact]
    public async Task ButtonTemplate_BindsTheLivePackPresentationThroughBaml()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var state = new AppearanceState();
            var viewModel = new ButtonWidgetViewModel(new ButtonWidgetConfig
            {
                Id = "baml-style",
                Icon = "steam",
                Width = 160,
                Height = 60,
            });
            viewModel.AttachAppearanceSource(state);

            var presenter = RealizeButton(viewModel);
            var initial = (presenter.IsOutline, presenter.IconOpacity);

            state.SetIconPack(IconPackIds.Outline);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);

            var outline = (
                IsOutline: presenter.IsOutline,
                IconOpacity: presenter.IconOpacity,
                StrokeVisible: IsStrokeVisible(presenter));

            state.SetIconPack(IconPackIds.Duotone);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);

            var duotone = (
                IsOutline: presenter.IsOutline,
                IconOpacity: presenter.IconOpacity,
                StrokeVisible: IsStrokeVisible(presenter));

            return (initial, outline, duotone);
        });

        Assert.Equal((false, 1d), result.initial);
        Assert.True(result.outline.IsOutline);
        Assert.Equal(1d, result.outline.IconOpacity, precision: 3);
        Assert.True(result.outline.StrokeVisible);
        Assert.False(result.duotone.IsOutline);
        Assert.Equal(IconPackPresentation.DuotoneOpacity, result.duotone.IconOpacity, precision: 3);
        Assert.False(result.duotone.StrokeVisible);
    }

    [Fact]
    public async Task DotSampler_CacheKeyIncludesThePresentation()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, presenter) = CreateDotPresenter(IconCatalog.PathDataFor("steam"));
            var firstPattern = presenter.DotMatrixForTest!.Pattern;
            var firstCount = presenter.DotPatternSampleCount;

            presenter.IsOutline = true;
            var outlinePattern = presenter.DotMatrixForTest!.Pattern;
            var outlineCount = presenter.DotPatternSampleCount;

            presenter.IconOpacity = IconPackPresentation.DuotoneOpacity;
            var duotonePattern = presenter.DotMatrixForTest!.Pattern;
            var duotoneCount = presenter.DotPatternSampleCount;

            return (
                firstCount,
                outlineCount,
                duotoneCount,
                SameOutline: ReferenceEquals(firstPattern, outlinePattern),
                SameDuotone: ReferenceEquals(outlinePattern, duotonePattern),
                AnyDots: firstPattern?.Any(dot => dot) == true);
        });

        Assert.Equal(1, result.firstCount);
        Assert.Equal(2, result.outlineCount);
        Assert.Equal(3, result.duotoneCount);
        Assert.False(result.SameOutline);
        Assert.False(result.SameDuotone);
        Assert.True(result.AnyDots);
    }

    private static bool IsStrokeVisible(WidgetIconPresenter presenter) =>
        Assert.IsType<Path>(presenter.FindName("StrokePath")).Visibility == Visibility.Visible;

    private static WidgetIconPresenter RealizeButton(ButtonWidgetViewModel viewModel)
    {
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(Load("/TouchPanel;component/Theme/Themes/Dark.xaml"));

        var template = Assert.IsType<DataTemplate>(
            Load("/TouchPanel;component/Widgets/ButtonWidget/ButtonWidgetTemplates.xaml")["Widget.Button"]);

        var content = new ContentPresenter
        {
            Content = viewModel,
            ContentTemplate = template,
        };

        var host = new Grid { Resources = resources };
        host.Children.Add(content);
        host.Measure(new Size(160, 60));
        host.Arrange(new Rect(0, 0, 160, 60));
        host.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        host.UpdateLayout();

        return Assert.IsType<WidgetIconPresenter>(
            FindDescendant<WidgetIconPresenter>(content, element => element.Name == "IconGlyph"));
    }

    private static (Grid Host, WidgetIconPresenter Presenter) CreateDotPresenter(string? pathData)
    {
        var host = new Grid { Width = 60, Height = 60 };
        host.Resources.MergedDictionaries.Add(Assert.IsType<ResourceDictionary>(
            Application.LoadComponent(new Uri(
                "/TouchPanel;component/Theme/Themes/Nothing.xaml",
                UriKind.Relative))));

        var presenter = new WidgetIconPresenter
        {
            PathData = pathData,
            IconSize = 40,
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

    private static ResourceDictionary Load(string componentUri) =>
        Assert.IsType<ResourceDictionary>(Application.LoadComponent(new Uri(componentUri, UriKind.Relative)));

    private static T? FindDescendant<T>(DependencyObject root, Func<T, bool> predicate)
        where T : DependencyObject
    {
        if (root is T match && predicate(match))
        {
            return match;
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            if (FindDescendant(VisualTreeHelper.GetChild(root, i), predicate) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
