using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Clock colon refinement (user-requested): the colon is two drawn circular dots sized from the Doto
/// Rounded digit dot at the current hero font size, not the font's colon glyph (which renders as two
/// 5-dot plus clusters and reads much thicker than the 5x7 digits). The dots blink with the existing
/// <see cref="ClockWidgetViewModel.ColonVisible"/> state, follow the value brush, and vanish for
/// colon-free date formats.
/// </summary>
public sealed class ClockColonDotTests
{
    private static readonly DateTimeOffset Noon = new(2026, 1, 1, 12, 45, 0, TimeSpan.Zero);

    [Fact]
    public async Task Template_DrawsTwoCircularDotsAndLeavesNoFontGlyphColon()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            using var clock = CreateClock(fontSize: 34);
            var presenter = Materialize(LoadTemplate(), clock);

            var colon = Assert.IsAssignableFrom<FrameworkElement>(FindByName(presenter, "ClockColon"));
            var upper = Assert.IsType<Ellipse>(FindByName(presenter, "ClockColonUpperDot"));
            var lower = Assert.IsType<Ellipse>(FindByName(presenter, "ClockColonLowerDot"));
            var gap = Assert.IsType<Border>(FindByName(presenter, "ClockColonGap"));

            // Two dot shapes (not TextBlocks) inside the colon slot, with no ":" text run left.
            Assert.NotEmpty(Descendants<Ellipse>(colon));
            Assert.DoesNotContain(Descendants<TextBlock>(colon), block => block.Text == ":");
            Assert.Equal(clock.ColonDotDiameter, upper.Width);
            Assert.Equal(clock.ColonDotDiameter, upper.Height);
            Assert.Equal(clock.ColonDotDiameter, lower.Width);
            Assert.Equal(clock.ColonDotDiameter, lower.Height);
            Assert.Equal(clock.ColonDotGap, gap.Height);

            // Foreground follows the value brush (including the disabled-tone trigger).
            var value = Assert.IsType<TextBlock>(FindByName(presenter, "ClockValue"));
            Assert.Same(value.Foreground, upper.Fill);
            Assert.Same(value.Foreground, lower.Fill);
        });
    }

    [Fact]
    public async Task DotsAndGap_ScaleWithTheHeroFontSize()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate();
            var small = DotMetrics(template, fontSize: 34);
            var large = DotMetrics(template, fontSize: 68);

            Assert.Equal(small.Diameter * 2, large.Diameter, precision: 6);
            Assert.Equal(small.Gap * 2, large.Gap, precision: 6);
            Assert.Equal(small.Width * 2, large.Width, precision: 6);

            // The value row's font size tracks the same override, so digits and dots scale together.
            Assert.Equal(68, large.FontSize);
        });
    }

    [Fact]
    public async Task Blink_HidesBothDotsThroughTheSharedColonContainer()
    {
        using var sta = new StaThread();
        var time = new FakeTimeProvider { UtcNow = Noon };
        using var clock = new ClockWidgetViewModel(
            new ClockWidgetConfig { Id = "clock-1", Mode = ClockMode.Time24 },
            timeProvider: time,
            culture: CultureInfo.InvariantCulture,
            timeZone: TimeZoneInfo.Utc);

        await sta.InvokeAsync(() =>
        {
            var presenter = Materialize(LoadTemplate(), clock);
            var colon = Assert.IsAssignableFrom<FrameworkElement>(FindByName(presenter, "ClockColon"));
            var upper = Assert.IsType<Ellipse>(FindByName(presenter, "ClockColonUpperDot"));
            var lower = Assert.IsType<Ellipse>(FindByName(presenter, "ClockColonLowerDot"));

            // Both dots live inside the shared colon container, so its blink state hides both.
            Assert.Equal(Visibility.Visible, upper.Visibility);
            Assert.Equal(Visibility.Visible, lower.Visibility);
            Assert.True(IsAncestor(colon, upper));
            Assert.True(IsAncestor(colon, lower));

            time.Advance(TimeSpan.FromSeconds(1));
            presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Assert.Equal(Visibility.Hidden, colon.Visibility);

            time.Advance(TimeSpan.FromSeconds(1));
            presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Assert.Equal(Visibility.Visible, colon.Visibility);
        });
    }

    [Fact]
    public async Task ColonFreeDateFormat_CollapsesTheDots()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            using var clock = CreateClock(mode: ClockMode.DateLong);
            var presenter = Materialize(LoadTemplate(), clock);
            var colon = Assert.IsAssignableFrom<FrameworkElement>(FindByName(presenter, "ClockColon"));

            Assert.False(clock.HasColon);
            Assert.Equal(Visibility.Collapsed, colon.Visibility);
        });
    }

    private static (double Diameter, double Gap, double Width, double FontSize) DotMetrics(DataTemplate template, double fontSize)
    {
        using var clock = CreateClock(fontSize: fontSize);
        var presenter = Materialize(template, clock);
        var upper = Assert.IsType<Ellipse>(FindByName(presenter, "ClockColonUpperDot"));
        var gap = Assert.IsType<Border>(FindByName(presenter, "ClockColonGap"));
        var value = Assert.IsType<TextBlock>(FindByName(presenter, "ClockValue"));
        return (upper.Width, gap.Height, clock.ColonSlotWidth, value.FontSize);
    }

    private static ClockWidgetViewModel CreateClock(
        double? fontSize = null,
        ClockMode mode = ClockMode.Time24) =>
        new(
            new ClockWidgetConfig
            {
                Id = "clock-1",
                X = 0,
                Y = 0,
                Width = 280,
                Height = 120,
                Label = "LOCAL TIME",
                Mode = mode,
                FontSize = fontSize,
            },
            timeProvider: new FakeTimeProvider { UtcNow = Noon },
            culture: CultureInfo.InvariantCulture,
            timeZone: TimeZoneInfo.Utc);

    private static ContentPresenter Materialize(DataTemplate template, object content)
    {
        var host = new Grid { Width = 340, Height = 180 };
        host.Resources.MergedDictionaries.Add(
            Assert.IsType<ResourceDictionary>(
                Application.LoadComponent(new Uri("/TouchPanel;component/Theme/Themes/Nothing.xaml", UriKind.Relative))));

        var presenter = new ContentPresenter
        {
            Content = content,
            ContentTemplate = template,
            Width = 300,
            Height = 160,
        };
        host.Children.Add(presenter);

        host.Measure(new Size(340, 180));
        host.Arrange(new Rect(0, 0, 340, 180));
        host.UpdateLayout();
        presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        host.UpdateLayout();
        return presenter;
    }

    private static DataTemplate LoadTemplate() =>
        Assert.IsType<DataTemplate>(
            Assert.IsType<ResourceDictionary>(
                Application.LoadComponent(new Uri(
                    "/TouchPanel;component/Widgets/ClockWidget/ClockWidgetTemplates.xaml",
                    UriKind.Relative)))["Widget.Clock"]);

    private static FrameworkElement? FindByName(DependencyObject root, string name)
    {
        if (root is FrameworkElement element && string.Equals(element.Name, name, StringComparison.Ordinal))
        {
            return element;
        }

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            if (FindByName(VisualTreeHelper.GetChild(root, i), name) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static bool IsAncestor(DependencyObject ancestor, DependencyObject child)
    {
        var current = VisualTreeHelper.GetParent(child);
        while (current is not null)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var descendant in Descendants<T>(child))
            {
                yield return descendant;
            }
        }
    }
}
