using System.Windows;
using System.Windows.Media;

namespace TouchPanel.Views.Controls;

/// <summary>
/// Pure segment geometry for <see cref="SegmentedBar"/> (user-requested segmented bar): the fixed
/// number of equal-width blocks, the small inter-segment gap, and the proportional fill count.
/// Kept free of WPF layout state so the 0 %/50 %/100 % math can be unit-tested directly.
/// </summary>
public static class SegmentBarLayout
{
    /// <summary>
    /// Default corner radius in DIPs for a segment. Zero keeps the blocks square with crisp
    /// device-pixel edges; the segmented bar is a solid-block meter, not a rounded pill.
    /// </summary>
    public const double DefaultCornerRadius = 0d;

    /// <summary>Clamps a non-finite or out-of-range segment count into a sane positive value.</summary>
    /// <param name="segmentCount">The requested number of segments.</param>
    /// <returns>The clamped count (at least 1).</returns>
    public static int NormalizeCount(int segmentCount) => Math.Clamp(segmentCount, 1, 256);

    /// <summary>
    /// Computes how many segments are filled for a 0–100 progress value. Full segments only: the
    /// fill is rounded to the nearest block (0 % → 0, 50 % of 24 → 12, 100 % → all).
    /// </summary>
    /// <param name="progress">The progress in <c>[0,100]</c>; non-finite values count as 0.</param>
    /// <param name="segmentCount">The total number of segments.</param>
    /// <returns>The filled segment count in <c>[0, count]</c>.</returns>
    public static int FilledCount(double progress, int segmentCount)
    {
        var count = NormalizeCount(segmentCount);
        if (!double.IsFinite(progress) || progress <= 0)
        {
            return 0;
        }

        if (progress >= 100)
        {
            return count;
        }

        var filled = (int)Math.Round(progress / 100d * count, MidpointRounding.AwayFromZero);
        return Math.Clamp(filled, 0, count);
    }

    /// <summary>
    /// Computes the width of one segment after subtracting the fixed gaps from the available width.
    /// Returns 0 when the track is too narrow to hold the gaps.
    /// </summary>
    /// <param name="width">The total track width in DIPs.</param>
    /// <param name="segmentCount">The total number of segments.</param>
    /// <param name="gap">The gap between adjacent segments in DIPs.</param>
    /// <returns>The segment width, never negative.</returns>
    public static double SegmentWidth(double width, int segmentCount, double gap)
    {
        var count = NormalizeCount(segmentCount);
        var safeWidth = double.IsFinite(width) && width > 0 ? width : 0;
        var safeGap = double.IsFinite(gap) && gap > 0 ? gap : 0;
        var available = safeWidth - safeGap * (count - 1);
        return available > 0 ? available / count : 0;
    }

    /// <summary>
    /// Gets the rectangle of the segment at <paramref name="index"/> (left to right), laid out with
    /// equal widths and fixed gaps.
    /// </summary>
    /// <param name="width">The total track width in DIPs.</param>
    /// <param name="height">The track height in DIPs.</param>
    /// <param name="segmentCount">The total number of segments.</param>
    /// <param name="gap">The gap between adjacent segments in DIPs.</param>
    /// <param name="index">The zero-based segment index.</param>
    /// <returns>The segment rectangle; empty when the track has no drawable width.</returns>
    public static Rect GetSegmentRect(double width, double height, int segmentCount, double gap, int index)
    {
        var count = NormalizeCount(segmentCount);
        var safeHeight = double.IsFinite(height) && height > 0 ? height : 0;
        var safeGap = double.IsFinite(gap) && gap > 0 ? gap : 0;
        var segmentWidth = SegmentWidth(width, count, safeGap);
        if (segmentWidth <= 0 || index < 0 || index >= count)
        {
            return Rect.Empty;
        }

        return new Rect(index * (segmentWidth + safeGap), 0, segmentWidth, safeHeight);
    }
}
