using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.Theme;
using TouchPanel.ViewModels;
using TouchPanel.Views;
using TouchPanel.Views.About;
using TouchPanel.Views.Controls;
using TouchPanel.Views.Hotkeys;
using TouchPanel.Views.Settings;
using TouchPanel.Views.Setup;

namespace TouchPanel.Tests.Theme;

/// <summary>
/// Theme-scoped typography plumbing: the six visible windows plus the widget page host inherit
/// <c>PanelFontFamily</c>; gauge/sparkline/slider/clock label lines opt into <c>MonoFontFamily</c>;
/// the Clock value is the one hero break on <c>DisplayFontFamily</c>; button/toggle/image-button/
/// label captions and the Bar label/value opt into <c>DotFontFamily</c>; icon glyphs stay explicitly
/// Segoe MDL2 Assets.
/// </summary>
public sealed class TypographyPlumbingTests
{
    private const string MonoFamilyMarker = "#Space Mono";
    private const string DisplayFamilyMarker = "#Doto Rounded";
    private const string DotFamilyMarker = "#Doto Rounded";
    private const string MdL2 = "Segoe MDL2 Assets";

    [Fact]
    public async Task VisibleWindowsAndWidgetPageHost_InheritPanelFontFamily()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var elements = new FrameworkElement[]
            {
                new MainWindow(),
                new EditOverlay(),
                new SettingsWindow(),
                new AboutWindow(),
                new HotkeysEditorWindow(),
                new FirstRunSetupWindow(),
                new WidgetPageHost(),
            };

            foreach (var element in elements)
            {
                try
                {
                    element.Resources.MergedDictionaries.Add(
                        Load("/TouchPanel;component/Theme/Themes/Nothing.xaml"));
                    element.InvalidateProperty(Control.FontFamilyProperty);
                    element.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);

                    var control = Assert.IsAssignableFrom<Control>(element);
                    Assert.Contains("Space Grotesk", control.FontFamily.Source, StringComparison.Ordinal);
                }
                finally
                {
                    if (element is Window window)
                    {
                        window.Close();
                    }
                }
            }
        });
    }

    [Theory]
    [InlineData("/TouchPanel;component/Widgets/GaugeWidget/GaugeWidgetTemplates.xaml", "Widget.Gauge", "GaugeLabel")]
    [InlineData("/TouchPanel;component/Widgets/SparklineWidget/SparklineWidgetTemplates.xaml", "Widget.Sparkline", "SparklineLabel")]
    [InlineData("/TouchPanel;component/Widgets/SliderWidget/SliderWidgetTemplates.xaml", "Widget.Slider", "SliderLabel")]
    [InlineData("/TouchPanel;component/Widgets/ClockWidget/ClockWidgetTemplates.xaml", "Widget.Clock", "ClockLabel")]
    public async Task WidgetLabelLines_UseMonoFontFamily(string templateUri, string templateKey, string elementName)
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(templateUri, templateKey);
            var presenter = Materialize(template, CreateContent(templateKey));

            var label = Assert.IsType<TextBlock>(FindByName(presenter, elementName));
            Assert.Contains(MonoFamilyMarker, label.FontFamily.Source, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("/TouchPanel;component/Widgets/ButtonWidget/ButtonWidgetTemplates.xaml", "Widget.Button", "ButtonLabel")]
    [InlineData("/TouchPanel;component/Widgets/ToggleWidget/ToggleWidgetTemplates.xaml", "Widget.Toggle", "ToggleLabel")]
    [InlineData("/TouchPanel;component/Widgets/ImageButtonWidget/ImageButtonWidgetTemplates.xaml", "Widget.ImageButton", "ButtonLabel")]
    [InlineData("/TouchPanel;component/Widgets/LabelWidget/LabelWidgetTemplates.xaml", "Widget.Label", "LabelText")]
    public async Task ButtonToggleImageButtonAndLabelCaptions_UseDotFontFamily(
        string templateUri,
        string templateKey,
        string elementName)
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(templateUri, templateKey);
            var presenter = Materialize(template, CreateContent(templateKey));

            var label = Assert.IsType<TextBlock>(FindByName(presenter, elementName));
            Assert.Contains(DotFamilyMarker, label.FontFamily.Source, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task DotWeights_AreThemeScoped_AndOnlyTheNothingThemesUseBold()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var source = Load("/TouchPanel;component/Theme/Colors.xaml");
            Assert.Equal(FontWeights.SemiBold, Assert.IsType<FontWeight>(Resolve(source, "DotCaptionWeight")));
            Assert.Equal(FontWeights.Normal, Assert.IsType<FontWeight>(Resolve(source, "DotLabelWeight")));
            Assert.False(source.Contains("DotTextWeight"));

            foreach (var themeId in new[]
                     {
                         ThemeIds.Dark, ThemeIds.Light, ThemeIds.HighContrast,
                         ThemeIds.Midnight, ThemeIds.Nord, ThemeIds.Oled,
                     })
            {
                Assert.True(ThemeIds.TryGetResourceUri(themeId, out var uri));
                var theme = Load(uri.OriginalString);
                Assert.Equal(FontWeights.SemiBold, Assert.IsType<FontWeight>(Resolve(theme, "DotCaptionWeight")));
                Assert.Equal(FontWeights.Normal, Assert.IsType<FontWeight>(Resolve(theme, "DotLabelWeight")));
                Assert.Null(Resolve(theme, "DotTextWeight"));
            }

            foreach (var themeId in new[] { ThemeIds.Nothing, ThemeIds.NothingLight })
            {
                Assert.True(ThemeIds.TryGetResourceUri(themeId, out var uri));
                var theme = Load(uri.OriginalString);
                Assert.Equal(FontWeights.Bold, Assert.IsType<FontWeight>(Resolve(theme, "DotCaptionWeight")));
                Assert.Equal(FontWeights.Bold, Assert.IsType<FontWeight>(Resolve(theme, "DotLabelWeight")));
                Assert.Null(Resolve(theme, "DotTextWeight"));
            }
        });
    }

    [Theory]
    [InlineData("/TouchPanel;component/Widgets/ButtonWidget/ButtonWidgetTemplates.xaml", "Widget.Button", "ButtonLabel", "DotCaptionWeight")]
    [InlineData("/TouchPanel;component/Widgets/ToggleWidget/ToggleWidgetTemplates.xaml", "Widget.Toggle", "ToggleLabel", "DotCaptionWeight")]
    [InlineData("/TouchPanel;component/Widgets/ImageButtonWidget/ImageButtonWidgetTemplates.xaml", "Widget.ImageButton", "ButtonLabel", "DotCaptionWeight")]
    [InlineData("/TouchPanel;component/Widgets/LabelWidget/LabelWidgetTemplates.xaml", "Widget.Label", "LabelText", "DotLabelWeight")]
    public async Task DotElements_BindTheirScopedWeightKey_WithoutHardCodingOne(
        string templateUri,
        string templateKey,
        string elementName,
        string expectedKey)
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(templateUri, templateKey);

            // Distinct sentinels prove which key each element reads: a hard-coded weight, or the
            // wrong key, cannot satisfy both values.
            var presenter = Materialize(
                template,
                CreateContent(templateKey),
                "/TouchPanel;component/Theme/Styles.xaml",
                ("DotCaptionWeight", FontWeights.ExtraBold),
                ("DotLabelWeight", FontWeights.Thin));

            var label = Assert.IsType<TextBlock>(FindByName(presenter, elementName));
            Assert.Equal(
                expectedKey == "DotCaptionWeight" ? FontWeights.ExtraBold : FontWeights.Thin,
                label.FontWeight);

            // A DynamicResource reference is stored as a resource expression, not as a hard-coded
            // FontWeight local value, so a later theme swap can still update it.
            Assert.IsNotType<FontWeight>(label.ReadLocalValue(TextBlock.FontWeightProperty));
        });
    }

    [Theory]
    [InlineData("BarLabel", "DotLabelWeight")]
    [InlineData("BarValue", "DotCaptionWeight")]
    public async Task BarText_BindsTheDotFamilyAndItsScopedWeightKey(string elementName, string expectedKey)
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(
                "/TouchPanel;component/Widgets/BarWidget/BarWidgetTemplates.xaml",
                "Widget.Bar");

            // Distinct sentinels prove each element reads its intended Dot*Weight key.
            var presenter = Materialize(
                template,
                CreateContent("Widget.Bar"),
                "/TouchPanel;component/Theme/Themes/Nothing.xaml",
                ("DotCaptionWeight", FontWeights.ExtraBold),
                ("DotLabelWeight", FontWeights.Thin));

            var text = Assert.IsType<TextBlock>(FindByName(presenter, elementName));
            Assert.Contains(DotFamilyMarker, text.FontFamily.Source, StringComparison.Ordinal);
            Assert.Equal(
                expectedKey == "DotCaptionWeight" ? FontWeights.ExtraBold : FontWeights.Thin,
                text.FontWeight);
            Assert.IsNotType<FontWeight>(text.ReadLocalValue(TextBlock.FontWeightProperty));
        });
    }

    [Fact]
    public async Task BarText_SystemThemesResolveToSegoeUiAndTheirCurrentWeights()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(
                "/TouchPanel;component/Widgets/BarWidget/BarWidgetTemplates.xaml",
                "Widget.Bar");
            var presenter = Materialize(
                template,
                CreateContent("Widget.Bar"),
                "/TouchPanel;component/Theme/Themes/Dark.xaml");

            var label = Assert.IsType<TextBlock>(FindByName(presenter, "BarLabel"));
            var value = Assert.IsType<TextBlock>(FindByName(presenter, "BarValue"));

            Assert.Equal("Segoe UI", label.FontFamily.Source);
            Assert.Equal("Segoe UI", value.FontFamily.Source);
            Assert.Equal(FontWeights.Normal, label.FontWeight);
            Assert.Equal(FontWeights.SemiBold, value.FontWeight);
        });
    }

    [Theory]
    [InlineData("/TouchPanel;component/Widgets/ButtonWidget/ButtonWidgetTemplates.xaml", "Widget.Button", "ButtonLabel", "SemiBold")]
    [InlineData("/TouchPanel;component/Widgets/ToggleWidget/ToggleWidgetTemplates.xaml", "Widget.Toggle", "ToggleLabel", "SemiBold")]
    [InlineData("/TouchPanel;component/Widgets/ImageButtonWidget/ImageButtonWidgetTemplates.xaml", "Widget.ImageButton", "ButtonLabel", "SemiBold")]
    [InlineData("/TouchPanel;component/Widgets/LabelWidget/LabelWidgetTemplates.xaml", "Widget.Label", "LabelText", "Normal")]
    public async Task DotElements_KeepTheirPreviousSystemWeight_AndUseBoldInNothing(
        string templateUri,
        string templateKey,
        string elementName,
        string systemWeightName)
    {
        var systemWeight = Weight(systemWeightName);
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(templateUri, templateKey);

            foreach (var (themeUri, expected) in new[]
                     {
                         ("/TouchPanel;component/Theme/Themes/Dark.xaml", systemWeight),
                         ("/TouchPanel;component/Theme/Themes/Nothing.xaml", FontWeights.Bold),
                     })
            {
                var presenter = Materialize(template, CreateContent(templateKey), themeUri);
                var label = Assert.IsType<TextBlock>(FindByName(presenter, elementName));

                Assert.Equal(expected, label.FontWeight);
                Assert.IsNotType<FontWeight>(label.ReadLocalValue(TextBlock.FontWeightProperty));
            }
        });
    }

    [Theory]
    [InlineData("/TouchPanel;component/Widgets/ButtonWidget/ButtonWidgetTemplates.xaml", "Widget.Button", "ButtonLabel", "SemiBold")]
    [InlineData("/TouchPanel;component/Widgets/LabelWidget/LabelWidgetTemplates.xaml", "Widget.Label", "LabelText", "Normal")]
    public async Task MissingScopedWeight_DegradesToTheInheritedWeightWithoutThrowing(
        string templateUri,
        string templateKey,
        string elementName,
        string expectedWeightName)
    {
        var expected = Weight(expectedWeightName);
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(templateUri, templateKey);

            // Only the styles are merged: both dot-weight keys are deliberately absent.
            var presenter = Materialize(
                template,
                CreateContent(templateKey),
                "/TouchPanel;component/Theme/Styles.xaml");

            var label = Assert.IsType<TextBlock>(FindByName(presenter, elementName));
            Assert.Equal(expected, label.FontWeight);
        });
    }

    [Fact]
    public async Task ClockValue_IsTheSingleHeroBreakOnDisplayFontFamily()    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(
                "/TouchPanel;component/Widgets/ClockWidget/ClockWidgetTemplates.xaml",
                "Widget.Clock");
            using var clock = new ClockWidgetViewModel(new ClockWidgetConfig
            {
                Id = "clock-1",
                X = 0,
                Y = 0,
                Width = 280,
                Height = 120,
                Label = "LOCAL TIME",
            });

            var presenter = Materialize(template, clock);
            var value = Assert.IsType<TextBlock>(FindByName(presenter, "ClockValue"));

            Assert.Contains(DisplayFamilyMarker, value.FontFamily.Source, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task ClockTemplate_SplitsHoursColonAndMinutesAndBlinkHidesOnlyTheColon()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(
                "/TouchPanel;component/Widgets/ClockWidget/ClockWidgetTemplates.xaml",
                "Widget.Clock");
            var time = new FakeTimeProvider { UtcNow = new DateTimeOffset(2026, 1, 1, 12, 45, 0, TimeSpan.Zero) };
            using var clock = new ClockWidgetViewModel(
                new ClockWidgetConfig { Id = "clock-1", X = 0, Y = 0, Width = 280, Height = 120, Label = "LOCAL TIME" },
                timeProvider: time,
                culture: System.Globalization.CultureInfo.InvariantCulture,
                timeZone: TimeZoneInfo.Utc);

            var presenter = Materialize(template, clock);
            var hours = Assert.IsType<TextBlock>(FindByName(presenter, "ClockValue"));
            var colon = Assert.IsAssignableFrom<FrameworkElement>(FindByName(presenter, "ClockColon"));
            var upper = Assert.IsType<System.Windows.Shapes.Ellipse>(FindByName(presenter, "ClockColonUpperDot"));
            var lower = Assert.IsType<System.Windows.Shapes.Ellipse>(FindByName(presenter, "ClockColonLowerDot"));
            var minutes = Assert.IsType<TextBlock>(FindByName(presenter, "ClockMinutes"));

            // User-requested refinement: the colon is two drawn dots, not the font glyph.
            Assert.IsNotType<TextBlock>(colon);
            Assert.Equal("12", hours.Text);
            Assert.Equal("45", minutes.Text);
            Assert.Equal(clock.DisplayText, hours.Text + ":" + minutes.Text);
            Assert.Equal(":", clock.ColonText);
            Assert.Equal(Visibility.Visible, colon.Visibility);

            // Both dots follow the value brush and the measured digit-dot diameter.
            Assert.Same(hours.Foreground, upper.Fill);
            Assert.Same(hours.Foreground, lower.Fill);
            Assert.Equal(clock.ColonDotDiameter, upper.Width);
            Assert.Equal(clock.ColonDotDiameter, lower.Height);

            time.Advance(TimeSpan.FromSeconds(1));
            presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Assert.Equal(Visibility.Hidden, colon.Visibility);

            time.Advance(TimeSpan.FromSeconds(1));
            presenter.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Assert.Equal(Visibility.Visible, colon.Visibility);
        });
    }

    [Fact]
    public async Task IconGlyphs_KeepHardCodedSegoeMdl2Assets()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var template = LoadTemplate(
                "/TouchPanel;component/Widgets/LabelWidget/LabelWidgetTemplates.xaml",
                "Widget.Label");
            using var label = new LabelWidgetViewModel(new LabelWidgetConfig
            {
                Id = "label-1",
                X = 0,
                Y = 0,
                Width = 200,
                Height = 80,
                Label = "Living room",
                Icon = "home",
            });

            var presenter = Materialize(template, label);
            var glyph = Assert.IsType<TextBlock>(FindByName(presenter, "IconGlyph"));
            Assert.Equal(MdL2, glyph.FontFamily.Source);

            var iconPresenter = new WidgetIconPresenter
            {
                Glyph = "\uE700",
                Foreground = Brushes.Black,
                IconSize = 24,
            };
            var host = new Grid { Width = 40, Height = 40 };
            host.Children.Add(iconPresenter);
            host.Measure(new Size(40, 40));
            host.Arrange(new Rect(0, 0, 40, 40));
            host.UpdateLayout();

            var iconText = Assert.IsType<TextBlock>(FindByName(iconPresenter, "GlyphText"));
            Assert.Equal(MdL2, iconText.FontFamily.Source);
        });
    }

    [Fact]
    public async Task MissingThemeFontResources_DegradeToTheSystemFontWithoutThrowing()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var window = new AboutWindow();
            var pageHost = new WidgetPageHost();
            try
            {
                Assert.Equal(SystemFonts.MessageFontFamily.Source, window.FontFamily.Source);
                Assert.Equal(SystemFonts.MessageFontFamily.Source, pageHost.FontFamily.Source);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static FontWeight Weight(string name) => name switch
    {
        nameof(FontWeights.Normal) => FontWeights.Normal,
        nameof(FontWeights.SemiBold) => FontWeights.SemiBold,
        nameof(FontWeights.Bold) => FontWeights.Bold,
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static object CreateContent(string templateKey) => templateKey switch
    {
        "Widget.Button" => new ButtonWidgetViewModel(new ButtonWidgetConfig
        {
            Id = "button-1", X = 0, Y = 0, Width = 280, Height = 90, Label = "Reboot",
        }),
        "Widget.Toggle" => new ToggleWidgetViewModel(new ToggleWidgetConfig
        {
            Id = "toggle-1", X = 0, Y = 0, Width = 280, Height = 90, Label = "Lights",
        }),
        "Widget.ImageButton" => new ImageButtonWidgetViewModel(new ImageButtonWidgetConfig
        {
            Id = "image-1", X = 0, Y = 0, Width = 120, Height = 120, Label = "Play", Icon = "play",
        }),
        "Widget.Label" => new LabelWidgetViewModel(new LabelWidgetConfig
        {
            Id = "label-2", X = 0, Y = 0, Width = 200, Height = 80, Label = "Living room",
        }),
        "Widget.Bar" => new BarWidgetViewModel(new BarWidgetConfig
        {
            Id = "bar-1", X = 0, Y = 0, Width = 280, Height = 90, Label = "CPU",
        }),
        "Widget.Gauge" => new GaugeWidgetViewModel(new GaugeWidgetConfig
        {
            Id = "gauge-1", X = 0, Y = 0, Width = 280, Height = 140, Label = "MEMORY",
        }),
        "Widget.Sparkline" => new SparklineWidgetViewModel(new SparklineWidgetConfig
        {
            Id = "spark-1", X = 0, Y = 0, Width = 280, Height = 120, Label = "NETWORK",
        }),
        "Widget.Slider" => new SliderWidgetViewModel(new SliderWidgetConfig
        {
            Id = "slider-1", X = 0, Y = 0, Width = 280, Height = 120, Label = "VOLUME",
        }),
        "Widget.Clock" => new ClockWidgetViewModel(new ClockWidgetConfig
        {
            Id = "clock-1", X = 0, Y = 0, Width = 280, Height = 120, Label = "LOCAL TIME",
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(templateKey)),
    };

    private static ContentPresenter Materialize(
        DataTemplate template,
        object content,
        string resourceUri = "/TouchPanel;component/Theme/Themes/Nothing.xaml",
        params (object Key, object Value)[] overrides)
    {
        var host = new Grid
        {
            Width = 340,
            Height = 180,
        };
        var resources = Load(resourceUri);
        foreach (var (key, value) in overrides)
        {
            resources[key] = value;
        }

        host.Resources.MergedDictionaries.Add(resources);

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

    private static DataTemplate LoadTemplate(string uri, string key)
    {
        var dictionary = Assert.IsType<ResourceDictionary>(
            Application.LoadComponent(new Uri(uri, UriKind.Relative)));
        return Assert.IsType<DataTemplate>(dictionary[key]);
    }

    private static ResourceDictionary Load(string componentUri) =>
        Assert.IsType<ResourceDictionary>(
            Application.LoadComponent(new Uri(componentUri, UriKind.Relative)));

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
}
