using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Template-level transparent-background coverage (user-requested addition): every widget family
/// routes its surface through the shared <see cref="AppearanceForegroundConverter"/>, so a transparent
/// effective brush lets the page background show through while the configured border/outline keeps
/// drawing. The transparent brush is real (not null), which keeps the surface hit-testable.
/// </summary>
public sealed class WidgetTransparentBackgroundTests
{
    private const string ConfiguredBackground = "#FF123456";

    public static TheoryData<string, string> WidgetFamilies => new()
    {
        { "Widget.Button", "/TouchPanel;component/Widgets/ButtonWidget/ButtonWidgetTemplates.xaml" },
        { "Widget.Toggle", "/TouchPanel;component/Widgets/ToggleWidget/ToggleWidgetTemplates.xaml" },
        { "Widget.ImageButton", "/TouchPanel;component/Widgets/ImageButtonWidget/ImageButtonWidgetTemplates.xaml" },
        { "Widget.Label", "/TouchPanel;component/Widgets/LabelWidget/LabelWidgetTemplates.xaml" },
        { "Widget.Clock", "/TouchPanel;component/Widgets/ClockWidget/ClockWidgetTemplates.xaml" },
        { "Widget.Gauge", "/TouchPanel;component/Widgets/GaugeWidget/GaugeWidgetTemplates.xaml" },
        { "Widget.Bar", "/TouchPanel;component/Widgets/BarWidget/BarWidgetTemplates.xaml" },
        { "Widget.Sparkline", "/TouchPanel;component/Widgets/SparklineWidget/SparklineWidgetTemplates.xaml" },
        { "Widget.Slider", "/TouchPanel;component/Widgets/SliderWidget/SliderWidgetTemplates.xaml" },
        { "Widget.Image", "/TouchPanel;component/Widgets/ImageWidget/ImageWidgetTemplates.xaml" },
    };

    [Theory]
    [MemberData(nameof(WidgetFamilies))]
    public async Task SurfaceBrushIsTransparentWhileTheBorderStillDraws(string templateKey, string templateUri)
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(templateUri, templateKey);
            using var widget = CreateWidget(templateKey, transparent: true);
            var presenter = Materialize(template, widget);

            // The view model's effective brush is the frozen transparent brush even though a
            // background colour is configured.
            var effective = Assert.IsAssignableFrom<SolidColorBrush>(widget.BackgroundBrush);
            Assert.Equal(Colors.Transparent, effective.Color);
            Assert.True(effective.IsFrozen);

            if (templateKey == "Widget.Label")
            {
                // The Label deliberately has no surface/border: the page already shows through.
                var root = Assert.IsType<Grid>(VisualTreeHelper.GetChild(presenter, 0));
                Assert.Null(root.Background);
                return;
            }

            var surface = FindSurface(presenter, out var border);
            var brush = surface switch
            {
                Border surfaceBorder => surfaceBorder.Background,
                Button surfaceButton => surfaceButton.Background,
                _ => null,
            };

            Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<SolidColorBrush>(brush).Color);

            // The outline is untouched: a visible, non-transparent border still draws.
            Assert.NotNull(border);
            Assert.True(border!.BorderThickness.Left > 0);
            var borderBrush = Assert.IsAssignableFrom<SolidColorBrush>(border.BorderBrush);
            Assert.True(borderBrush.Color.A > 0);
        });
    }

    [Fact]
    public async Task TransparentToggle_KeepsTheAccentOnLayer()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(
                "/TouchPanel;component/Widgets/ToggleWidget/ToggleWidgetTemplates.xaml",
                "Widget.Toggle");
            var toggle = new ToggleWidgetConfig
            {
                Id = "toggle-on",
                X = 0,
                Y = 0,
                Width = 240,
                Height = 120,
                Label = "LIGHTS",
                InitialOn = true,
                Background = ConfiguredBackground,
                TransparentBackground = true,
            };

            using var widget = new ToggleWidgetViewModel(toggle);
            var presenter = Materialize(template, widget);

            var button = Assert.IsType<Button>(FindSurface(presenter, out _));
            Assert.Equal(Colors.Transparent, Assert.IsType<SolidColorBrush>(button.Background).Color);

            var onLayer = Descendants<Border>(button).Single(candidate => candidate.Name == "OnLayer");
            Assert.Equal(1, onLayer.Opacity);

            var accent = Assert.IsType<SolidColorBrush>(onLayer.Background);
            Assert.True(accent.Color.A > 0);
            Assert.NotEqual(Colors.Transparent, accent.Color);
        });
    }

    [Theory]
    [MemberData(nameof(WidgetFamilies))]
    public async Task TurningTheOptionOff_RestoresTheConfiguredSurfaceColour(string templateKey, string templateUri)
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(templateUri, templateKey);
            using var widget = CreateWidget(templateKey, transparent: false);
            var presenter = Materialize(template, widget);

            Assert.Equal(
                Color.FromArgb(0xFF, 0x12, 0x34, 0x56),
                Assert.IsType<SolidColorBrush>(widget.BackgroundBrush).Color);

            if (templateKey == "Widget.Label")
            {
                return;
            }

            var surface = FindSurface(presenter, out _);
            var brush = surface switch
            {
                Border surfaceBorder => surfaceBorder.Background,
                Button surfaceButton => surfaceButton.Background,
                _ => null,
            };

            Assert.Equal(
                Color.FromArgb(0xFF, 0x12, 0x34, 0x56),
                Assert.IsType<SolidColorBrush>(brush).Color);
        });
    }

    private static FrameworkElement FindSurface(DependencyObject presenter, out Border? border)
    {
        var root = Assert.IsAssignableFrom<FrameworkElement>(VisualTreeHelper.GetChild(presenter, 0));
        switch (root)
        {
            case Border rootBorder:
                border = rootBorder;
                return rootBorder;
            case Button rootButton:
                border = FindSurfaceBorder(rootButton);
                return rootButton;
            case Grid grid:
                var button = Descendants<Button>(grid).FirstOrDefault();
                if (button is not null)
                {
                    border = FindSurfaceBorder(button);
                    return button;
                }

                // Sparkline/Slider wrap their surface Border in a root Grid (the Label has none).
                var surfaceBorder = Descendants<Border>(grid)
                    .FirstOrDefault(candidate => candidate.Background is not null);
                if (surfaceBorder is not null)
                {
                    border = surfaceBorder;
                    return surfaceBorder;
                }

                break;
        }

        throw new InvalidOperationException("No widget surface was found in the materialized template.");
    }

    private static Border? FindSurfaceBorder(Button button) =>
        Descendants<Border>(button).FirstOrDefault(candidate => candidate.Name == "Surface");

    private static WidgetViewModelBase CreateWidget(string templateKey, bool transparent)
    {
        WidgetConfig config = templateKey switch
        {
            "Widget.Button" => new ButtonWidgetConfig { Id = "button-1", Label = "Reboot" },
            "Widget.Toggle" => new ToggleWidgetConfig { Id = "toggle-1", Label = "Lights" },
            "Widget.ImageButton" => new ImageButtonWidgetConfig { Id = "image-1", Label = "Play", Icon = "play" },
            "Widget.Label" => new LabelWidgetConfig { Id = "label-1", Label = "Living room" },
            "Widget.Clock" => new ClockWidgetConfig { Id = "clock-1", Label = "LOCAL TIME" },
            "Widget.Gauge" => new GaugeWidgetConfig { Id = "gauge-1", Label = "MEMORY", Sensor = "cpu.total" },
            "Widget.Bar" => new BarWidgetConfig { Id = "bar-1", Label = "CPU", Sensor = "cpu.total" },
            "Widget.Sparkline" => new SparklineWidgetConfig { Id = "spark-1", Label = "NETWORK", Sensor = "cpu.total" },
            "Widget.Slider" => new SliderWidgetConfig { Id = "slider-1", Label = "VOLUME" },
            "Widget.Image" => new ImageWidgetConfig { Id = "img-1", Label = "Image" },
            _ => throw new ArgumentOutOfRangeException(nameof(templateKey)),
        };

        config.X = 0;
        config.Y = 0;
        config.Width = 240;
        config.Height = 120;
        config.Background = ConfiguredBackground;
        config.TransparentBackground = transparent;

        return config switch
        {
            ButtonWidgetConfig button => new ButtonWidgetViewModel(button),
            ToggleWidgetConfig toggle => new ToggleWidgetViewModel(toggle),
            ImageButtonWidgetConfig imageButton => new ImageButtonWidgetViewModel(imageButton),
            LabelWidgetConfig label => new LabelWidgetViewModel(label),
            ClockWidgetConfig clock => new ClockWidgetViewModel(clock, timeZone: TimeZoneInfo.Utc),
            GaugeWidgetConfig gauge => new GaugeWidgetViewModel(gauge),
            BarWidgetConfig bar => new BarWidgetViewModel(bar),
            SparklineWidgetConfig sparkline => new SparklineWidgetViewModel(sparkline),
            SliderWidgetConfig slider => new SliderWidgetViewModel(slider),
            ImageWidgetConfig image => new ImageWidgetViewModel(image),
            _ => throw new ArgumentOutOfRangeException(nameof(templateKey)),
        };
    }

    private static ContentPresenter Materialize(DataTemplate template, object content)
    {
        var host = new Grid
        {
            Width = 340,
            Height = 200,
            Background = Brushes.Magenta, // the "page" colour that must show through
        };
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

        host.Measure(new Size(340, 200));
        host.Arrange(new Rect(0, 0, 340, 200));
        host.UpdateLayout();
        presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        host.UpdateLayout();
        return presenter;
    }

    private static DataTemplate LoadTemplate(string uri, string key) =>
        Assert.IsType<DataTemplate>(
            Assert.IsType<ResourceDictionary>(
                Application.LoadComponent(new Uri(uri, UriKind.Relative)))[key]);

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
