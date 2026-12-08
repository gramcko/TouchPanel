using System.Windows;
using System.Windows.Media;

namespace TouchPanel.Views.Controls;

/// <summary>
/// Lightweight segmented meter used by the Bar widget (user-requested replacement for the smooth
/// fill): a fixed number of equal blocks (<see cref="SegmentCount"/>, default 24) with small gaps,
/// where the first <see cref="SegmentBarLayout.FilledCount"/> blocks paint in <see cref="FillBrush"/>
/// and the rest in <see cref="EmptyBrush"/>. Rendered directly in <see cref="OnRender"/>, so a
/// progress change is one invalidation and one drawing pass; no per-tick visual tree churn.
/// </summary>
public sealed class SegmentedBar : FrameworkElement
{
    /// <summary>Identifies the <see cref="Progress"/> dependency property (0–100).</summary>
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress),
        typeof(double),
        typeof(SegmentedBar),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceProgress));

    /// <summary>Identifies the <see cref="SegmentCount"/> dependency property (default 24).</summary>
    public static readonly DependencyProperty SegmentCountProperty = DependencyProperty.Register(
        nameof(SegmentCount),
        typeof(int),
        typeof(SegmentedBar),
        new FrameworkPropertyMetadata(24, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceSegmentCount));

    /// <summary>Identifies the <see cref="SegmentGap"/> dependency property (default 2 DIPs).</summary>
    public static readonly DependencyProperty SegmentGapProperty = DependencyProperty.Register(
        nameof(SegmentGap),
        typeof(double),
        typeof(SegmentedBar),
        new FrameworkPropertyMetadata(2d, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceGap));

    /// <summary>Identifies the <see cref="CornerRadius"/> dependency property (default 0 DIPs = square).</summary>
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius),
        typeof(double),
        typeof(SegmentedBar),
        new FrameworkPropertyMetadata(SegmentBarLayout.DefaultCornerRadius, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceRadius));

    /// <summary>Identifies the <see cref="FillBrush"/> dependency property.</summary>
    public static readonly DependencyProperty FillBrushProperty = DependencyProperty.Register(
        nameof(FillBrush),
        typeof(Brush),
        typeof(SegmentedBar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="EmptyBrush"/> dependency property.</summary>
    public static readonly DependencyProperty EmptyBrushProperty = DependencyProperty.Register(
        nameof(EmptyBrush),
        typeof(Brush),
        typeof(SegmentedBar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gets or sets the progress in <c>[0,100]</c>; values are clamped and non-finite → 0.</summary>
    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    /// <summary>Gets or sets the number of segments (clamped to 1–256; default 24).</summary>
    public int SegmentCount
    {
        get => (int)GetValue(SegmentCountProperty);
        set => SetValue(SegmentCountProperty, value);
    }

    /// <summary>Gets or sets the gap between segments in DIPs (default 2).</summary>
    public double SegmentGap
    {
        get => (double)GetValue(SegmentGapProperty);
        set => SetValue(SegmentGapProperty, value);
    }

    /// <summary>
    /// Gets or sets the segment corner radius in DIPs (default 0 → square blocks; a positive value
    /// rounds the corners but is not used by the Bar widget).
    /// </summary>
    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    /// <summary>Gets or sets the brush of the filled segments.</summary>
    public Brush? FillBrush
    {
        get => (Brush?)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the empty segments (disabled/border tone).</summary>
    public Brush? EmptyBrush
    {
        get => (Brush?)GetValue(EmptyBrushProperty);
        set => SetValue(EmptyBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        var width = ActualWidth;
        var height = ActualHeight;
        if (!(width > 0) || !(height > 0))
        {
            return;
        }

        var count = SegmentCount;
        var gap = SegmentGap;
        var filled = SegmentBarLayout.FilledCount(Progress, count);
        var radius = Math.Min(CornerRadius, height / 2d);
        var dpi = VisualTreeHelper.GetDpi(this);

        for (var index = 0; index < count; index++)
        {
            var brush = index < filled ? FillBrush : EmptyBrush;
            if (brush is null)
            {
                continue;
            }

            var rect = SegmentBarLayout.GetSegmentRect(width, height, count, gap, index);
            if (rect.IsEmpty)
            {
                return;
            }

            var snapped = SnapToPixels(rect, dpi);
            if (snapped.Width <= 0)
            {
                continue;
            }

            if (radius > 0)
            {
                drawingContext.DrawRoundedRectangle(brush, null, snapped, radius, radius);
            }
            else
            {
                drawingContext.DrawRectangle(brush, null, snapped);
            }
        }
    }

    private static Rect SnapToPixels(Rect rect, DpiScale dpi)
    {
        var left = Math.Round(rect.Left * dpi.DpiScaleX) / dpi.DpiScaleX;
        var right = Math.Round(rect.Right * dpi.DpiScaleX) / dpi.DpiScaleX;
        var top = Math.Round(rect.Top * dpi.DpiScaleY) / dpi.DpiScaleY;
        var bottom = Math.Round(rect.Bottom * dpi.DpiScaleY) / dpi.DpiScaleY;
        return new Rect(
            left,
            top,
            Math.Max(0, right - left),
            Math.Max(0, bottom - top));
    }

    private static object CoerceProgress(DependencyObject d, object baseValue)
    {
        var value = (double)baseValue;
        return double.IsFinite(value) ? Math.Clamp(value, 0d, 100d) : 0d;
    }

    private static object CoerceSegmentCount(DependencyObject d, object baseValue) =>
        SegmentBarLayout.NormalizeCount((int)baseValue);

    private static object CoerceGap(DependencyObject d, object baseValue)
    {
        var value = (double)baseValue;
        return double.IsFinite(value) && value > 0 ? value : 0d;
    }

    private static object CoerceRadius(DependencyObject d, object baseValue)
    {
        var value = (double)baseValue;
        return double.IsFinite(value) && value > 0 ? value : 0d;
    }
}
