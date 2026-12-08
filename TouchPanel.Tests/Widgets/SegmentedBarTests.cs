using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TouchPanel.Tests.TestSupport;
using TouchPanel.Views.Controls;

namespace TouchPanel.Tests.Widgets;

/// <summary>
/// Segmented Bar geometry (user-requested replacement for the smooth fill): the pure 0 %/50 %/100 %
/// fill math, equal segment widths with fixed gaps, the segmented control defaults and clamping,
/// and a render smoke check that filled and empty blocks are painted with their configured tones.
/// </summary>
public sealed class SegmentedBarTests
{
    [Theory]
    [InlineData(0d, 0)]
    [InlineData(50d, 12)]
    [InlineData(100d, 24)]
    [InlineData(25d, 6)]
    [InlineData(42.5d, 10)]
    [InlineData(1d, 0)]
    [InlineData(-5d, 0)]
    [InlineData(150d, 24)]
    public void FilledCount_IsProportionalAndClamped(double progress, int expected)
    {
        Assert.Equal(expected, SegmentBarLayout.FilledCount(progress, 24));
    }

    [Fact]
    public void FilledCount_HandlesNonFiniteProgressAndTinyCounts()
    {
        Assert.Equal(0, SegmentBarLayout.FilledCount(double.NaN, 24));
        Assert.Equal(0, SegmentBarLayout.FilledCount(double.PositiveInfinity, 24));
        Assert.Equal(1, SegmentBarLayout.FilledCount(100, 0));
    }

    [Fact]
    public void SegmentWidth_LeavesASmallFixedGapBetweenEverySegment()
    {
        const double width = 240;
        const int count = 24;
        const double gap = 2;

        var segmentWidth = SegmentBarLayout.SegmentWidth(width, count, gap);

        Assert.Equal((width - gap * (count - 1)) / count, segmentWidth, precision: 9);
        Assert.Equal(width, segmentWidth * count + gap * (count - 1), precision: 9);
        Assert.Equal(0, SegmentBarLayout.SegmentWidth(10, 24, 2));
    }

    [Fact]
    public void SegmentRects_AreEqualWidthAndSeparatedByTheGap()
    {
        const double width = 240;
        const double height = 18;
        const int count = 24;
        const double gap = 2;

        var first = SegmentBarLayout.GetSegmentRect(width, height, count, gap, 0);
        var second = SegmentBarLayout.GetSegmentRect(width, height, count, gap, 1);
        var last = SegmentBarLayout.GetSegmentRect(width, height, count, gap, count - 1);

        Assert.Equal(0, first.Left);
        Assert.Equal(height, first.Height);
        Assert.Equal(first.Width, second.Width, precision: 9);
        Assert.Equal(first.Right + gap, second.Left, precision: 9);
        Assert.Equal(width, last.Right, precision: 9);
        Assert.True(SegmentBarLayout.GetSegmentRect(width, height, count, gap, count).IsEmpty);
    }

    [Fact]
    public async Task Control_DefaultsToTwentyFourSegmentsAndClampsProgress()
    {
        using var sta = new StaThread();

        await sta.InvokeAsync(() =>
        {
            var bar = new SegmentedBar();

            Assert.Equal(SegmentBarLayout.DefaultCornerRadius, bar.CornerRadius);
            Assert.Equal(0d, bar.CornerRadius);
            Assert.Equal(24, bar.SegmentCount);
            Assert.Equal(2d, bar.SegmentGap);

            bar.CornerRadius = -3;
            Assert.Equal(0d, bar.CornerRadius);

            bar.Progress = 150;
            Assert.Equal(100, bar.Progress);

            bar.Progress = -10;
            Assert.Equal(0, bar.Progress);

            bar.Progress = double.NaN;
            Assert.Equal(0, bar.Progress);
        });
    }

    [Fact]
    public void PureLayout_DefaultsToSquareSegments()
    {
        Assert.Equal(0d, SegmentBarLayout.DefaultCornerRadius);
    }

    [Fact]
    public async Task Control_DrawsSquareSegmentCorners()
    {
        using var sta = new StaThread();

        var (topLeft, bottomRight) = await sta.InvokeAsync(() =>
        {
            var fill = new SolidColorBrush(Color.FromRgb(0xD7, 0x19, 0x21));
            var bar = new SegmentedBar
            {
                Width = 240,
                Height = 18,
                SegmentCount = 1,
                SegmentGap = 2,
                Progress = 100,
                FillBrush = fill,
                EmptyBrush = Brushes.Black,
            };

            var host = new Grid
            {
                Width = 240,
                Height = 18,
                Background = Brushes.White,
            };
            host.Children.Add(bar);
            host.Measure(new Size(240, 18));
            host.Arrange(new Rect(0, 0, 240, 18));
            host.UpdateLayout();

            var bitmap = new RenderTargetBitmap(240, 18, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(host);

            var stride = 240 * 4;
            var pixels = new byte[18 * stride];
            bitmap.CopyPixels(pixels, stride, 0);

            Color At(int x, int y)
            {
                var index = (y * stride) + (x * 4);
                return Color.FromArgb(pixels[index + 3], pixels[index + 2], pixels[index + 1], pixels[index]);
            }

            return (At(0, 0), At(239, 17));
        });

        Assert.Equal(Color.FromRgb(0xD7, 0x19, 0x21), topLeft);
        Assert.Equal(Color.FromRgb(0xD7, 0x19, 0x21), bottomRight);
    }

    [Fact]
    public async Task Control_PaintsFilledAndEmptySegmentsWithTheConfiguredBrushes()
    {
        using var sta = new StaThread();

        var (filledPixels, emptyPixels) = await sta.InvokeAsync(() =>
        {
            var fill = new SolidColorBrush(Color.FromRgb(0xD7, 0x19, 0x21));
            var empty = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x26));
            var bar = new SegmentedBar
            {
                Width = 240,
                Height = 18,
                SegmentCount = 10,
                SegmentGap = 2,
                CornerRadius = 0,
                Progress = 50,
                FillBrush = fill,
                EmptyBrush = empty,
            };

            var host = new Grid
            {
                Width = 240,
                Height = 18,
                Background = Brushes.White,
            };
            host.Children.Add(bar);
            host.Measure(new Size(240, 18));
            host.Arrange(new Rect(0, 0, 240, 18));
            host.UpdateLayout();

            var bitmap = new RenderTargetBitmap(240, 18, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(host);

            var stride = 240 * 4;
            var pixels = new byte[18 * stride];
            bitmap.CopyPixels(pixels, stride, 0);

            var filled = 0;
            var emptyCount = 0;
            for (var index = 0; index < pixels.Length; index += 4)
            {
                var blue = pixels[index];
                var green = pixels[index + 1];
                var red = pixels[index + 2];
                if (red == 0xD7 && green == 0x19 && blue == 0x21)
                {
                    filled++;
                }
                else if (red == 0x26 && green == 0x26 && blue == 0x26)
                {
                    emptyCount++;
                }
            }

            return (filled, emptyCount);
        });

        Assert.True(filledPixels > 0, "no filled segments were painted");
        Assert.True(emptyPixels > 0, "no empty segments were painted");
    }
}
