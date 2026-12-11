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
/// Writes the <c>dots</c> style-pack preview (user-requested addition): dark and light themes with
/// the dots pack, showing brand, line-art, and glyph icons at 20/24/32/40 DIP, plus a Nothing-theme
/// comparison. The PNG is written under the test temp folder for manual inspection.
/// </summary>
public sealed class DotsPackPreviewTests
{
    private const string PreviewRelativePath = "opencode/dots-pack-preview.png";

    [Fact]
    public async Task DotsPack_RendersDarkLightAndNothingPreview()
    {
        using var sta = new StaThread();

        var result = await sta.InvokeAsync(() =>
        {
            var icons = new (string Id, string Caption)[]
            {
                ("steam", "brand steam"),
                ("discord", "brand discord"),
                ("headphones", "line headphones"),
                ("power", "glyph power"),
                ("download", "glyph download"),
            };

            var groups = new (string Caption, string ThemeFile, string Pack, bool UseDots, double[] Sizes)[]
            {
                ("Dark + dots pack", "Dark.xaml", IconPackIds.Dots, true, [20, 24, 32, 40]),
                ("Light + dots pack", "Light.xaml", IconPackIds.Dots, true, [20, 24, 32, 40]),
                ("Nothing theme + dots pack", "Nothing.xaml", IconPackIds.Dots, true, [32]),
                ("Nothing theme + default pack", "Nothing.xaml", IconPackIds.Default, false, [32]),
            };

            const int labelWidth = 140;
            const int cellWidth = 70;
            const int groupHeaderHeight = 24;
            const int sizeHeaderHeight = 22;
            const int cellHeight = 64;
            var sizeColumns = groups.Sum(group => group.Sizes.Length);
            var width = labelWidth + (cellWidth * sizeColumns);
            var height = 30 + groupHeaderHeight + sizeHeaderHeight + (cellHeight * icons.Length);

            var sheet = new Grid
            {
                Width = width,
                Height = height,
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x12, 0x12)),
            };

            sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
            for (var column = 0; column < sizeColumns; column++)
            {
                sheet.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cellWidth) });
            }

            sheet.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            sheet.RowDefinitions.Add(new RowDefinition { Height = new GridLength(groupHeaderHeight) });
            sheet.RowDefinitions.Add(new RowDefinition { Height = new GridLength(sizeHeaderHeight) });
            for (var row = 0; row < icons.Length; row++)
            {
                sheet.RowDefinitions.Add(new RowDefinition { Height = new GridLength(cellHeight) });
            }

            var title = new TextBlock
            {
                Text = "dots icon pack - dark/light at 20/24/32/40 DIP, with Nothing comparison",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
            };
            Grid.SetColumnSpan(title, sizeColumns + 1);
            sheet.Children.Add(title);

            var columnIndex = 1;
            foreach (var group in groups)
            {
                var groupHeader = new TextBlock
                {
                    Text = group.Caption,
                    FontSize = 9,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                };
                Grid.SetRow(groupHeader, 1);
                Grid.SetColumn(groupHeader, columnIndex);
                Grid.SetColumnSpan(groupHeader, group.Sizes.Length);
                sheet.Children.Add(groupHeader);

                foreach (var size in group.Sizes)
                {
                    var sizeHeader = new TextBlock
                    {
                        Text = $"{size:0} DIP",
                        FontSize = 9,
                        Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, 0, 2),
                    };
                    Grid.SetRow(sizeHeader, 2);
                    Grid.SetColumn(sizeHeader, columnIndex);
                    sheet.Children.Add(sizeHeader);
                    columnIndex++;
                }
            }

            for (var row = 0; row < icons.Length; row++)
            {
                var label = new TextBlock
                {
                    Text = icons[row].Caption,
                    FontSize = 11,
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0),
                };
                Grid.SetRow(label, row + 3);
                sheet.Children.Add(label);
            }

            columnIndex = 1;
            foreach (var group in groups)
            {
                foreach (var size in group.Sizes)
                {
                    for (var row = 0; row < icons.Length; row++)
                    {
                        var cell = CreateCell(group.ThemeFile, group.Pack, group.UseDots, icons[row].Id, size);
                        Grid.SetRow(cell, row + 3);
                        Grid.SetColumn(cell, columnIndex);
                        sheet.Children.Add(cell);
                    }

                    columnIndex++;
                }
            }

            sheet.Measure(new Size(width, height));
            sheet.Arrange(new Rect(0, 0, width, height));
            sheet.UpdateLayout();

            var bitmapWidth = width;
            var bitmapHeight = height;
            var bitmap = new RenderTargetBitmap(bitmapWidth, bitmapHeight, 96, 96, PixelFormats.Pbgra32);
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

            return (Path: path, Length: new FileInfo(path).Length, Width: bitmapWidth, Height: bitmapHeight);
        });

        Assert.True(File.Exists(result.Path), $"preview was not written at {result.Path}");
        Assert.True(result.Length > 2048, $"preview is unexpectedly small ({result.Length} bytes)");
        Assert.True(result.Width > 500);
        Assert.True(result.Height > 300);
    }

    private static Border CreateCell(
        string themeFile,
        string pack,
        bool useDots,
        string iconId,
        double iconSize)
    {
        var theme = Assert.IsType<ResourceDictionary>(
            Application.LoadComponent(new Uri(
                "/TouchPanel;component/Theme/Themes/" + themeFile,
                UriKind.Relative)));

        var background = Assert.IsType<SolidColorBrush>(theme["PanelBackgroundBrush"]);
        var foreground = Assert.IsType<SolidColorBrush>(theme["PanelForegroundBrush"]);

        Assert.True(WidgetIconResolver.TryResolve(pack, iconId, out var visual));

        var presenter = new WidgetIconPresenter
        {
            Glyph = visual.Glyph,
            PathData = visual.PathData,
            Stroke = visual.Stroke,
            StrokeUnits = visual.StrokeUnits,
            IsOutline = visual.IsOutline,
            IconOpacity = visual.Opacity,
            IconUseDots = useDots,
            IconSize = iconSize,
            Foreground = foreground,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        return new Border
        {
            Background = background,
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0x88, 0x88, 0x88)),
            BorderThickness = new Thickness(1),
            Child = presenter,
            Resources = theme,
        };
    }
}
