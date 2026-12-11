using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.Views.Controls;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Writes the pack-presentation preview required by the icon-pack fix: four packs (default, filled,
/// outline, duotone) with a brand icon and the <c>power</c> glyph, in Nothing dark and light. Each
/// cell shows the smooth rendering beside the Nothing dot-matrix rendering so both presentations are
/// visible. The PNG is written under the test temp folder for manual inspection.
/// </summary>
public sealed class IconPackPreviewTests
{
    private const string PreviewRelativePath = "opencode/icon-packs-preview.png";

    [Fact]
    public async Task FourPacks_RenderTheNothingDarkAndLightPreview()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            const int packLabelWidth = 110;
            const int cellWidth = 108;
            const int cellHeight = 82;

            var columns = new (string ThemeFile, string IconId, string Caption)[]
            {
                ("Nothing.xaml", "steam", "Nothing dark - brand"),
                ("Nothing.xaml", "power", "Nothing dark - power"),
                ("NothingLight.xaml", "steam", "Nothing light - brand"),
                ("NothingLight.xaml", "power", "Nothing light - power"),
            };

            var sheet = new Grid
            {
                Width = packLabelWidth + (cellWidth * columns.Length),
                Height = 30 + 26 + (cellHeight * IconPackIds.All.Count),
                Background = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x18)),
            };

            sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(packLabelWidth) });
            foreach (var _ in columns)
            {
                sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cellWidth) });
            }

            sheet.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            sheet.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });
            for (var index = 0; index < IconPackIds.All.Count; index++)
            {
                sheet.RowDefinitions.Add(new RowDefinition { Height = new GridLength(cellHeight) });
            }

            var title = new TextBlock
            {
                Text = "Icon pack presentation - smooth (left) and Nothing dots (right)",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
            };
            Grid.SetColumnSpan(title, columns.Length + 1);
            sheet.Children.Add(title);

            for (var column = 0; column < columns.Length; column++)
            {
                var header = new TextBlock
                {
                    Text = columns[column].Caption,
                    FontSize = 10,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                };
                Grid.SetRow(header, 1);
                Grid.SetColumn(header, column + 1);
                sheet.Children.Add(header);
            }

            for (var packIndex = 0; packIndex < IconPackIds.All.Count; packIndex++)
            {
                var pack = IconPackIds.All[packIndex];
                var label = new TextBlock
                {
                    Text = pack,
                    FontSize = 12,
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0),
                };
                Grid.SetRow(label, packIndex + 2);
                sheet.Children.Add(label);

                for (var column = 0; column < columns.Length; column++)
                {
                    var cell = CreateCell(pack, columns[column].ThemeFile, columns[column].IconId);
                    Grid.SetRow(cell, packIndex + 2);
                    Grid.SetColumn(cell, column + 1);
                    sheet.Children.Add(cell);
                }
            }

            sheet.Measure(new Size(sheet.Width, sheet.Height));
            sheet.Arrange(new Rect(0, 0, sheet.Width, sheet.Height));
            sheet.UpdateLayout();

            var width = (int)Math.Ceiling(sheet.Width);
            var height = (int)Math.Ceiling(sheet.Height);
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(sheet);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            var folder = Path.Combine(Path.GetTempPath(), Path.GetDirectoryName(PreviewRelativePath)!);
            Directory.CreateDirectory(folder);
            var path = Path.Combine(Path.GetTempPath(), PreviewRelativePath);
            using (var stream = File.Create(path))
            {
                encoder.Save(stream);
            }

            return (Path: path, Length: new FileInfo(path).Length, width, height);
        });

        Assert.True(File.Exists(result.Path), $"preview was not written at {result.Path}");
        Assert.True(result.Length > 1024, $"preview is unexpectedly small ({result.Length} bytes)");
        Assert.True(result.width > 400);
        Assert.True(result.height > 300);
    }

    private static Border CreateCell(string pack, string themeFile, string iconId)
    {
        var theme = Assert.IsType<ResourceDictionary>(
            Application.LoadComponent(new Uri(
                "/TouchPanel;component/Theme/Themes/" + themeFile,
                UriKind.Relative)));

        var background = Assert.IsType<SolidColorBrush>(theme["PanelBackgroundBrush"]);
        var foreground = Assert.IsType<SolidColorBrush>(theme["PanelForegroundBrush"]);

        Assert.True(WidgetIconResolver.TryResolve(pack, iconId, out var visual));

        var smooth = CreatePresenter(visual, foreground, dotIcons: false);
        var dotted = CreatePresenter(visual, foreground, dotIcons: null);

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        content.Children.Add(smooth);
        content.Children.Add(dotted);

        var caption = new TextBlock
        {
            Text = "smooth  |  dots",
            FontSize = 9,
            Foreground = foreground,
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        var stack = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        stack.Children.Add(content);
        stack.Children.Add(caption);

        return new Border
        {
            Background = background,
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0x88, 0x88, 0x88)),
            BorderThickness = new Thickness(1),
            Child = stack,
            Resources = theme,
        };
    }

    private static WidgetIconPresenter CreatePresenter(
        IconVisual visual,
        Brush foreground,
        bool? dotIcons)
    {
        var presenter = new WidgetIconPresenter
        {
            Glyph = visual.Glyph,
            PathData = visual.PathData,
            Stroke = visual.Stroke,
            StrokeUnits = visual.StrokeUnits,
            IsOutline = visual.IsOutline,
            IconOpacity = visual.Opacity,
            IconSize = 30,
            Foreground = foreground,
            Margin = new Thickness(3, 0, 3, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };

        if (dotIcons is { } value)
        {
            presenter.DotIcons = value;
        }

        return presenter;
    }
}
