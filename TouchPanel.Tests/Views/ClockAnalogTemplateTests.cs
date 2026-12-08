using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels;
using TouchPanel.Views.Controls;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Analog Clock template (user-requested addition): the widget switches between the existing digital
/// row and the new analog face through the view model's style flags, the optional label stays above
/// either face, and the disabled foreground treatment reaches both. The editor wiring is asserted in
/// the property-editor tests and in the XAML name check.
/// </summary>
public sealed class ClockAnalogTemplateTests
{
    private static readonly DateTimeOffset ThreeOClock = new(2026, 1, 1, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task StyleSwitch_ShowsExactlyOneFace()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            using var clock = CreateClock(ClockStyle.Digital);
            var presenter = Materialize(LoadTemplate(), clock);

            var digital = Assert.IsAssignableFrom<FrameworkElement>(FindByName(presenter, "ClockValueRow"));
            var analog = Assert.IsAssignableFrom<FrameworkElement>(FindByName(presenter, "ClockAnalog"));

            Assert.Equal(Visibility.Visible, digital.Visibility);
            Assert.Equal(Visibility.Collapsed, analog.Visibility);

            clock.ApplyConfig(new ClockWidgetConfig
            {
                Id = "clock-1",
                Width = 280,
                Height = 160,
                ClockStyle = ClockStyle.Analog,
                Label = "LOCAL TIME",
            });
            presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            presenter.UpdateLayout();

            Assert.Equal(Visibility.Collapsed, digital.Visibility);
            Assert.Equal(Visibility.Visible, analog.Visibility);

            var face = Assert.IsType<AnalogClock>(FindByName(presenter, "ClockAnalogFace"));
            Assert.Equal(90d, face.HourAngle, precision: 9);
            Assert.Equal(0d, face.MinuteAngle, precision: 9);
            Assert.Equal(0d, face.SecondAngle, precision: 9);
        });
    }

    [Fact]
    public async Task Label_IsOptionalAboveBothFaces()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            using var withLabel = CreateClock(ClockStyle.Analog, label: "LOCAL TIME");
            var labelled = Materialize(LoadTemplate(), withLabel);
            var label = Assert.IsType<TextBlock>(FindByName(labelled, "ClockLabel"));
            Assert.Equal(Visibility.Visible, label.Visibility);
            Assert.Equal("LOCAL TIME", label.Text);

            using var withoutLabel = CreateClock(ClockStyle.Analog, label: null);
            var bare = Materialize(LoadTemplate(), withoutLabel);
            var bareLabel = Assert.IsType<TextBlock>(FindByName(bare, "ClockLabel"));
            Assert.Equal(Visibility.Collapsed, bareLabel.Visibility);
        });
    }

    [Fact]
    public async Task Disabled_ForcesTheDisabledForegroundOnTheAnalogFace()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            using var clock = CreateClock(ClockStyle.Analog, enabled: false);
            var presenter = Materialize(LoadTemplate(), clock);
            var face = Assert.IsType<AnalogClock>(FindByName(presenter, "ClockAnalogFace"));

            var disabled = Assert.IsAssignableFrom<Brush>(face.TryFindResource("PanelDisabledForegroundBrush"));
            Assert.Same(disabled, face.ForegroundBrush);
        });
    }

    [Fact]
    public void EditorXaml_ExposesTheStylePickerAndAnalogOnlySecondHandCheckbox()
    {
        var root = FindRepositoryRoot();
        var overlay = File.ReadAllText(Path.Combine(root, "TouchPanel", "Views", "EditOverlay.xaml"));
        var template = File.ReadAllText(
            Path.Combine(root, "TouchPanel", "Widgets", "ClockWidget", "ClockWidgetTemplates.xaml"));

        Assert.Contains("x:Name=\"ClockStyleBox\"", overlay, StringComparison.Ordinal);
        Assert.Contains("Text=\"Clock style\"", overlay, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{Binding ClockStyleOptions}\"", overlay, StringComparison.Ordinal);
        Assert.Contains("SelectedItem=\"{Binding SelectedClockStyle}\"", overlay, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ShowSecondHandBox\"", overlay, StringComparison.Ordinal);
        Assert.Contains("Content=\"Show second hand\"", overlay, StringComparison.Ordinal);
        Assert.Contains("IsChecked=\"{Binding ShowSecondHand}\"", overlay, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"{Binding IsAnalogClock", overlay, StringComparison.Ordinal);

        Assert.Contains("controls:AnalogClock", template, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"{Binding IsAnalog", template, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"{Binding IsDigital", template, StringComparison.Ordinal);
    }

    private static ClockWidgetViewModel CreateClock(
        ClockStyle style,
        string? label = "LOCAL TIME",
        bool enabled = true) =>
        new(
            new ClockWidgetConfig
            {
                Id = "clock-1",
                X = 0,
                Y = 0,
                Width = 280,
                Height = 160,
                Label = label,
                Mode = ClockMode.Time24,
                ClockStyle = style,
                IsEnabled = enabled,
            },
            timeProvider: new FakeTimeProvider { UtcNow = ThreeOClock },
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

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TouchPanel.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory!.FullName;
    }
}
