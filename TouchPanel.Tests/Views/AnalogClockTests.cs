using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TouchPanel.Tests.TestSupport;
using TouchPanel.Views.Controls;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Analog clock control (user-requested addition): pure face ratios/geometry, a non-empty render at
/// a sample time, and accent-coloured second-hand pixels that disappear when the hand is disabled.
/// The face scales from the smaller dimension and carries no hard-coded colour, so the theme and the
/// per-widget accent keep working.
/// </summary>
public sealed class AnalogClockTests
{
    private static readonly Brush Foreground = Brushes.White;
    private static readonly Brush Accent = CreateBrush(Color.FromRgb(0xFF, 0x33, 0x66));

    [Fact]
    public void FaceUsesTheSmallerDimensionAndTheDocumentedRatios()
    {
        Assert.Equal(120d, AnalogClockLayout.FaceDiameter(200, 120));
        Assert.Equal(120d, AnalogClockLayout.FaceDiameter(120, 300));
        Assert.Equal(0d, AnalogClockLayout.FaceDiameter(0, 200));
        Assert.Equal(new Point(100, 60), AnalogClockLayout.Center(200, 120));

        Assert.Equal(1.5 / 180d, AnalogClockLayout.RingThicknessFactor);
        Assert.Equal(2.6 / 180d, AnalogClockLayout.HourHandThicknessFactor);
        Assert.Equal(1.8 / 180d, AnalogClockLayout.MinuteHandThicknessFactor);
        Assert.Equal(1.0 / 180d, AnalogClockLayout.SecondHandThicknessFactor);
        Assert.Equal(2.5 / 180d, AnalogClockLayout.CentreDotDiameterFactor);
        Assert.Equal(12, AnalogClockLayout.TickCount);
        Assert.Equal(0.35, AnalogClockLayout.RingOpacity);
        Assert.Equal(0.55, AnalogClockLayout.TickOpacity);

        Assert.True(AnalogClockLayout.HourHandLengthFactor < AnalogClockLayout.MinuteHandLengthFactor);
        Assert.True(AnalogClockLayout.MinuteHandLengthFactor < AnalogClockLayout.SecondHandLengthFactor);
        Assert.True(AnalogClockLayout.SecondHandLengthFactor < AnalogClockLayout.TickRadiusFactor);
    }

    [Fact]
    public void PointAt_StartsAtTwelveAndRunsClockwise()
    {
        var center = new Point(100, 100);

        var twelve = AnalogClockLayout.PointAt(center, 10, 0);
        var three = AnalogClockLayout.PointAt(center, 10, 90);
        var six = AnalogClockLayout.PointAt(center, 10, 180);
        var nine = AnalogClockLayout.PointAt(center, 10, 270);

        Assert.Equal(100d, twelve.X, precision: 9);
        Assert.Equal(90d, twelve.Y, precision: 9);
        Assert.Equal(110d, three.X, precision: 9);
        Assert.Equal(100d, three.Y, precision: 9);
        Assert.Equal(100d, six.X, precision: 9);
        Assert.Equal(110d, six.Y, precision: 9);
        Assert.Equal(90d, nine.X, precision: 9);
        Assert.Equal(100d, nine.Y, precision: 9);
    }

    [Fact]
    public void DpiSnapping_IsPureAndDevicePixelAligned()
    {
        var dpi = new DpiScale(1.5, 1.5);

        Assert.Equal(16d / 1.5d, AnalogClockLayout.SnapLength(10.4, dpi), precision: 9);

        var snapped = AnalogClockLayout.SnapToPixels(new Point(10.4, 20.6), dpi);
        Assert.Equal(16d / 1.5d, snapped.X, precision: 9);
        Assert.Equal(31d / 1.5d, snapped.Y, precision: 9);
    }

    [Fact]
    public async Task OnRender_PaintsANonEmptyFaceAtASampleTime()
    {
        using var sta = new StaThread();

        var visiblePixels = await sta.InvokeAsync(() =>
        {
            var clock = new AnalogClock
            {
                Width = 200,
                Height = 200,
                HourAngle = 90,
                MinuteAngle = 0,
                SecondAngle = 180,
                ShowSecondHand = true,
                ForegroundBrush = Foreground,
                AccentBrush = Accent,
            };

            return CountVisible(Render(clock, 200));
        });

        Assert.True(visiblePixels > 500, $"only {visiblePixels} face pixels were painted");
    }

    [Fact]
    public async Task SecondHand_UsesTheAccentBrushAndDisappearsWhenDisabled()
    {
        using var sta = new StaThread();

        var (shown, hidden) = await sta.InvokeAsync(() =>
        {
            static AnalogClock Create(bool showSecondHand) => new()
            {
                Width = 200,
                Height = 200,
                HourAngle = 270,
                MinuteAngle = 90,
                SecondAngle = 180,
                ShowSecondHand = showSecondHand,
                ForegroundBrush = Foreground,
                AccentBrush = Accent,
            };

            return (CountAccent(Render(Create(showSecondHand: true), 200)),
                CountAccent(Render(Create(showSecondHand: false), 200)));
        });

        Assert.True(shown > 0, "the accent second hand was not painted");
        Assert.Equal(0, hidden);
    }

    [Fact]
    public async Task SecondHand_DoesNotPaintWithoutAnAccentBrush()
    {
        using var sta = new StaThread();

        var accentPixels = await sta.InvokeAsync(() =>
        {
            var clock = new AnalogClock
            {
                Width = 200,
                Height = 200,
                HourAngle = 90,
                MinuteAngle = 180,
                SecondAngle = 270,
                ShowSecondHand = true,
                ForegroundBrush = Foreground,
                AccentBrush = null,
            };

            return CountAccent(Render(clock, 200));
        });

        Assert.Equal(0, accentPixels);
    }

    private static BitmapSource Render(AnalogClock clock, int size)
    {
        var host = new Grid { Width = size, Height = size };
        host.Children.Add(clock);
        host.Measure(new Size(size, size));
        host.Arrange(new Rect(0, 0, size, size));
        host.UpdateLayout();

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(host);
        return bitmap;
    }

    private static int CountVisible(BitmapSource bitmap)
    {
        var pixels = CopyPixels(bitmap);
        var count = 0;
        for (var index = 3; index < pixels.Length; index += 4)
        {
            if (pixels[index] > 0)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountAccent(BitmapSource bitmap)
    {
        var pixels = CopyPixels(bitmap);
        var count = 0;
        for (var index = 0; index < pixels.Length; index += 4)
        {
            // Pbgra32 is premultiplied; compare the red dominance so antialiased edges still count.
            var blue = pixels[index];
            var green = pixels[index + 1];
            var red = pixels[index + 2];
            var alpha = pixels[index + 3];
            if (alpha > 0 && red > green + 40 && red > blue + 40)
            {
                count++;
            }
        }

        return count;
    }

    private static byte[] CopyPixels(BitmapSource bitmap)
    {
        var stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    private static Brush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
