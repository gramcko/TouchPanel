using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels;
using TouchPanel.Views;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Pager counter visibility and dot typography (user-requested addition): the counter hides/shows
/// live while the dots stay, and both the page tabs and the numeric counter bind the theme-scoped
/// <c>DotFontFamily</c>/<c>DotCaptionWeight</c> keys (Nothing gets Doto/bold, system themes keep
/// Segoe UI/semibold).
/// </summary>
public sealed class PagePagerCounterAndTypographyTests
{
    [Fact]
    public async Task CounterHidesAndShowsLive_WhileTheDotsStay()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (host, view, viewModel) = Materialize("/TouchPanel;component/Theme/Themes/Nothing.xaml");
            var label = Assert.IsType<TextBlock>(view.FindName("PageIndicatorText"));
            var dots = Assert.IsType<ItemsControl>(view.FindName("PageDots"));
            var indicator = Assert.IsType<Border>(view.FindName("PageIndicator"));

            var initialVisibility = label.Visibility;
            var initialText = label.Text;
            var initialDots = dots.Visibility;
            var initialCount = dots.Items.Count;
            var initialActive = viewModel.ActivePageId;

            viewModel.ShowPageCounter = false;
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            host.UpdateLayout();
            var hiddenVisibility = label.Visibility;
            var hiddenText = label.Text;
            var hiddenDots = dots.Visibility;
            var hiddenCount = dots.Items.Count;
            var hiddenActive = viewModel.ActivePageId;

            viewModel.ShowPageCounter = true;
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            host.UpdateLayout();
            var shownVisibility = label.Visibility;
            var shownText = label.Text;
            var shownDots = dots.Visibility;
            var shownActive = viewModel.ActivePageId;

            return (
                initialVisibility,
                initialText,
                initialDots,
                initialCount,
                initialActive,
                hiddenVisibility,
                hiddenText,
                hiddenDots,
                hiddenCount,
                hiddenActive,
                shownVisibility,
                shownText,
                shownDots,
                shownActive,
                indicatorVisibility: indicator.Visibility);
        });

        Assert.Equal(Visibility.Visible, result.initialVisibility);
        Assert.Equal("2 / 3", result.initialText);
        Assert.Equal(Visibility.Visible, result.initialDots);
        Assert.Equal(3, result.initialCount);
        Assert.Equal("second", result.initialActive);

        Assert.Equal(Visibility.Collapsed, result.hiddenVisibility);
        Assert.Equal(string.Empty, result.hiddenText);
        Assert.Equal(Visibility.Visible, result.hiddenDots);
        Assert.Equal(3, result.hiddenCount);
        Assert.Equal("second", result.hiddenActive);

        Assert.Equal(Visibility.Visible, result.shownVisibility);
        Assert.Equal("2 / 3", result.shownText);
        Assert.Equal(Visibility.Visible, result.shownDots);
        Assert.Equal("second", result.shownActive);
        Assert.Equal(Visibility.Visible, result.indicatorVisibility);
    }

    [Fact]
    public async Task NothingPager_UsesDotoForTabsAndCounter_WithBoldWeight()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, view, _) = Materialize("/TouchPanel;component/Theme/Themes/Nothing.xaml");
            var tab = FindDescendant<Button>(view);
            var label = Assert.IsType<TextBlock>(view.FindName("PageIndicatorText"));
            return (
                TabFont: tab.FontFamily.Source,
                TabWeight: tab.FontWeight,
                CounterFont: label.FontFamily.Source,
                CounterWeight: label.FontWeight);
        });

        Assert.Contains("Doto Rounded", result.TabFont, StringComparison.Ordinal);
        Assert.Equal(FontWeights.Bold, result.TabWeight);
        Assert.Contains("Doto Rounded", result.CounterFont, StringComparison.Ordinal);
        Assert.Equal(FontWeights.Bold, result.CounterWeight);
    }

    [Fact]
    public async Task DarkPager_KeepsTheSystemFontAndSemiboldWeight()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, view, _) = Materialize("/TouchPanel;component/Theme/Themes/Dark.xaml");
            var tab = FindDescendant<Button>(view);
            var label = Assert.IsType<TextBlock>(view.FindName("PageIndicatorText"));
            return (
                TabFont: tab.FontFamily.Source,
                TabWeight: tab.FontWeight,
                CounterFont: label.FontFamily.Source,
                CounterWeight: label.FontWeight);
        });

        Assert.Equal("Segoe UI", result.TabFont);
        Assert.Equal(FontWeights.SemiBold, result.TabWeight);
        Assert.Equal("Segoe UI", result.CounterFont);
        Assert.Equal(FontWeights.SemiBold, result.CounterWeight);
    }

    [Fact]
    public async Task BothPagerTemplates_BindTheDotCaptionKeys()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var (_, view, _) = Materialize(
                "/TouchPanel;component/Theme/Themes/Dark.xaml",
                ("DotFontFamily", new FontFamily("Consolas")),
                ("DotCaptionWeight", FontWeights.Thin));
            var tab = FindDescendant<Button>(view);
            var label = Assert.IsType<TextBlock>(view.FindName("PageIndicatorText"));
            return (
                TabFont: tab.FontFamily.Source,
                TabWeight: tab.FontWeight,
                CounterFont: label.FontFamily.Source,
                CounterWeight: label.FontWeight,
                TabLocalWeight: tab.ReadLocalValue(Control.FontWeightProperty),
                CounterLocalWeight: label.ReadLocalValue(TextBlock.FontWeightProperty));
        });

        Assert.Equal("Consolas", result.TabFont);
        Assert.Equal(FontWeights.Thin, result.TabWeight);
        Assert.Equal("Consolas", result.CounterFont);
        Assert.Equal(FontWeights.Thin, result.CounterWeight);

        // DynamicResource references, not hard-coded local values: a later theme swap still updates.
        Assert.IsNotType<FontWeight>(result.TabLocalWeight);
        Assert.IsNotType<FontWeight>(result.CounterLocalWeight);
    }

    private static (Grid Host, PageSwitcherView View, PageSwitcherViewModel ViewModel) Materialize(
        string themeUri,
        params (object Key, object Value)[] overrides)
    {
        var config = new PanelConfig
        {
            SchemaVersion = PanelConfig.CurrentSchemaVersion,
            ActivePageId = "second",
            Window = new WindowConfig { ShowPageCounter = true },
            Pages =
            [
                new PageConfig { Id = "first", Widgets = [] },
                new PageConfig { Id = "second", Widgets = [] },
                new PageConfig { Id = "third", Widgets = [] },
            ],
        };

        var viewModel = new PageSwitcherViewModel(config, new FakePageSwitchService());
        var view = new PageSwitcherView { DataContext = viewModel };

        var host = new Grid { Width = 420, Height = 260 };
        var theme = Assert.IsType<ResourceDictionary>(
            Application.LoadComponent(new Uri(themeUri, UriKind.Relative)));
        foreach (var (key, value) in overrides)
        {
            theme[key] = value;
        }

        host.Resources.MergedDictionaries.Add(theme);
        host.Children.Add(view);
        host.Measure(new Size(420, 260));
        host.Arrange(new Rect(0, 0, 420, 260));
        host.UpdateLayout();
        view.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        host.UpdateLayout();
        return (host, view, viewModel);
    }

    private static T FindDescendant<T>(DependencyObject root)
        where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
            {
                return match;
            }

            try
            {
                return FindDescendant<T>(child);
            }
            catch (InvalidOperationException)
            {
                // Keep searching siblings when this subtree has no match.
            }
        }

        throw new InvalidOperationException($"No {typeof(T).Name} was found in the visual tree.");
    }
}
