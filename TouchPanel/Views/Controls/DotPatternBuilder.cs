namespace TouchPanel.Views.Controls;

/// <summary>
/// Pure grid/threshold math for the Nothing dot-matrix widget icons (user-requested addition). The
/// caller rasterizes the normal icon rendering, converts the alpha channel into one coverage value
/// per cell, and this type turns those values into the on/off dot pattern and the per-dot radius.
/// Kept WPF-free so the sampling policy is unit-testable without a render target.
/// </summary>
/// <remarks>
/// <para>The grid is 11x11 (121 dots, inside the 144-ellipse budget) with a 28 % coverage
/// threshold. A larger grid than the original 9x9 keeps the counters of thin glyphs (microphone,
/// headphones, line art) instead of rounding them away.</para>
/// <para>Each cell is probed at nine centre-weighted positions; every probe reads the maximum alpha
/// in a one-pixel neighbourhood, so a hairline stroke that a plain pixel mean would dilute to a few
/// percent still registers. The dot radius then scales with the cell coverage inside
/// <see cref="MinDotRadiusRatio"/>..<see cref="MaxDotRadiusRatio"/>: a cell at the threshold still
/// gets a visibly smaller dot, and a fully covered cell gets a near-touching one.</para>
/// </remarks>
public static class DotPatternBuilder
{
    /// <summary>Dots per side of the icon box (an 11x11 matrix).</summary>
    public const int DefaultGridSize = 11;

    /// <summary>Minimum cell coverage for a dot to be drawn (28%).</summary>
    public const double DefaultThreshold = 0.28;

    /// <summary>Dot radius ratio for a cell exactly at the coverage threshold.</summary>
    public const double MinDotRadiusRatio = 0.22;

    /// <summary>Dot radius ratio for a fully covered cell.</summary>
    public const double MaxDotRadiusRatio = 0.46;

    /// <summary>
    /// Centre-weighted probe layout: <c>x</c>/<c>y</c> are cell-relative positions (0..1) and
    /// <c>weight</c> is the centre bias. Corner weight 1.25 × 4 plus edge 2 × 4 plus centre 3 sums to
    /// 16; the lightest probe row still contributes 4.5/16 = 28.1 %, so a one-pixel line crossing any
    /// row of the cell clears the threshold.
    /// </summary>
    private static readonly (double X, double Y, double Weight)[] CentreProbes =
    [
        (0.2, 0.2, 1.25),
        (0.5, 0.2, 2d),
        (0.8, 0.2, 1.25),
        (0.2, 0.5, 2d),
        (0.5, 0.5, 3d),
        (0.8, 0.5, 2d),
        (0.2, 0.8, 1.25),
        (0.5, 0.8, 2d),
        (0.8, 0.8, 1.25),
    ];

    private const double ProbeWeightTotal = 16d;

    /// <summary>
    /// Maps a normalized cell coverage value to the dot radius as a fraction of the smaller cell
    /// dimension. Below the threshold the cell draws no dot (0); at the threshold the dot is
    /// <see cref="MinDotRadiusRatio"/> and it grows linearly to <see cref="MaxDotRadiusRatio"/> at
    /// full coverage. Non-finite values draw nothing.
    /// </summary>
    /// <param name="coverage">The 0..1 cell coverage.</param>
    /// <param name="threshold">The coverage at or above which a dot is drawn.</param>
    /// <returns>A radius ratio in <c>[0, MaxDotRadiusRatio]</c>; 0 means no dot.</returns>
    public static double DotRadiusRatio(double coverage, double threshold = DefaultThreshold)
    {
        if (!double.IsFinite(coverage) || !double.IsFinite(threshold) || coverage < threshold)
        {
            return 0d;
        }

        if (threshold >= 1d)
        {
            return coverage >= 1d ? MaxDotRadiusRatio : 0d;
        }

        var normalized = Math.Clamp((coverage - threshold) / (1d - threshold), 0d, 1d);
        return MinDotRadiusRatio + ((MaxDotRadiusRatio - MinDotRadiusRatio) * normalized);
    }

    /// <summary>
    /// Builds an on/off pattern from one normalized coverage value per grid cell
    /// (<c>gridSize * gridSize</c> entries, row-major). A cell exactly at the threshold counts as
    /// covered, so a hard edge is never lost to floating-point rounding.
    /// </summary>
    /// <param name="coverage">One 0..1 coverage value per cell, row-major.</param>
    /// <param name="gridSize">Dots per side; at least 2.</param>
    /// <param name="threshold">Coverage at or above which a dot is drawn.</param>
    /// <returns>A row-major pattern with one entry per cell.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="coverage"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for an invalid grid size or threshold.</exception>
    /// <exception cref="ArgumentException">Thrown when the coverage count does not match the grid.</exception>
    public static bool[] Build(
        IReadOnlyList<double> coverage,
        int gridSize = DefaultGridSize,
        double threshold = DefaultThreshold)
    {
        ArgumentNullException.ThrowIfNull(coverage);
        ValidateGridSize(gridSize);
        ValidateThreshold(threshold);

        var cellCount = gridSize * gridSize;
        if (coverage.Count != cellCount)
        {
            throw new ArgumentException(
                $"Expected {cellCount} coverage values for a {gridSize}x{gridSize} grid.",
                nameof(coverage));
        }

        var pattern = new bool[cellCount];
        for (var index = 0; index < cellCount; index++)
        {
            pattern[index] = coverage[index] >= threshold;
        }

        return pattern;
    }

    /// <summary>
    /// Measures per-cell coverage from a BGRA/Pbgra alpha buffer. Each cell is sampled at nine
    /// centre-weighted probe positions; every probe takes the maximum alpha in a one-pixel
    /// neighbourhood, so a thin stroke crossing a cell is not averaged away. The weighted mean of
    /// those probes is the cell coverage (0..1).
    /// </summary>
    /// <param name="alpha">One alpha byte per pixel, row-major.</param>
    /// <param name="pixelWidth">The raster width in pixels; at least 1.</param>
    /// <param name="pixelHeight">The raster height in pixels; at least 1.</param>
    /// <param name="gridSize">Dots per side; at least 2.</param>
    /// <returns>One 0..1 coverage value per cell, row-major.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="alpha"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for invalid dimensions.</exception>
    /// <exception cref="ArgumentException">Thrown when the buffer is shorter than the raster.</exception>
    public static double[] MeasureCoverage(byte[] alpha, int pixelWidth, int pixelHeight, int gridSize = DefaultGridSize)
    {
        ArgumentNullException.ThrowIfNull(alpha);
        if (pixelWidth < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelWidth), pixelWidth, "The raster width must be positive.");
        }

        if (pixelHeight < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pixelHeight), pixelHeight, "The raster height must be positive.");
        }

        ValidateGridSize(gridSize);

        var required = pixelWidth * pixelHeight;
        if (alpha.Length < required)
        {
            throw new ArgumentException(
                $"Expected at least {required} alpha bytes for a {pixelWidth}x{pixelHeight} raster.",
                nameof(alpha));
        }

        var cellWidth = (double)pixelWidth / gridSize;
        var cellHeight = (double)pixelHeight / gridSize;
        var coverage = new double[gridSize * gridSize];
        for (var row = 0; row < gridSize; row++)
        {
            var cellTop = row * cellHeight;
            for (var column = 0; column < gridSize; column++)
            {
                var cellLeft = column * cellWidth;
                var weighted = 0d;
                foreach (var probe in CentreProbes)
                {
                    var x = cellLeft + (probe.X * cellWidth);
                    var y = cellTop + (probe.Y * cellHeight);
                    weighted += SamplePeak(alpha, pixelWidth, pixelHeight, x, y) * probe.Weight;
                }

                coverage[(row * gridSize) + column] = weighted / ProbeWeightTotal;
            }
        }

        return coverage;
    }

    /// <summary>Convenience wrapper: measures coverage and applies the default threshold in one call.</summary>
    /// <param name="alpha">One alpha byte per pixel, row-major.</param>
    /// <param name="pixelWidth">The raster width in pixels.</param>
    /// <param name="pixelHeight">The raster height in pixels.</param>
    /// <param name="gridSize">Dots per side.</param>
    /// <param name="threshold">Coverage at or above which a dot is drawn.</param>
    /// <returns>A row-major on/off pattern.</returns>
    public static bool[] BuildFromAlpha(
        byte[] alpha,
        int pixelWidth,
        int pixelHeight,
        int gridSize = DefaultGridSize,
        double threshold = DefaultThreshold) =>
        Build(MeasureCoverage(alpha, pixelWidth, pixelHeight, gridSize), gridSize, threshold);

    private static void ValidateGridSize(int gridSize)
    {
        if (gridSize < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(gridSize), gridSize, "The grid must have at least 2 cells per side.");
        }
    }

    private static void ValidateThreshold(double threshold)
    {
        if (!double.IsFinite(threshold) || threshold < 0d || threshold > 1d)
        {
            throw new ArgumentOutOfRangeException(nameof(threshold), threshold, "The threshold must be between 0 and 1.");
        }
    }

    /// <summary>
    /// Returns the maximum alpha (0..1) in a one-pixel neighbourhood around the probe position.
    /// The maximum, rather than a bilinear mean, is what keeps a hairline crossing the cell visible:
    /// a one-pixel line covers only a fraction of a cell, but it is still the strongest signal in it.
    /// </summary>
    private static double SamplePeak(byte[] alpha, int pixelWidth, int pixelHeight, double x, double y)
    {
        var centreX = Math.Clamp((int)Math.Floor(x), 0, pixelWidth - 1);
        var centreY = Math.Clamp((int)Math.Floor(y), 0, pixelHeight - 1);
        var peak = 0;

        for (var offsetY = -1; offsetY <= 1; offsetY++)
        {
            var sampleY = centreY + offsetY;
            if (sampleY < 0 || sampleY >= pixelHeight)
            {
                continue;
            }

            var rowOffset = sampleY * pixelWidth;
            for (var offsetX = -1; offsetX <= 1; offsetX++)
            {
                var sampleX = centreX + offsetX;
                if (sampleX < 0 || sampleX >= pixelWidth)
                {
                    continue;
                }

                var value = alpha[rowOffset + sampleX];
                if (value > peak)
                {
                    peak = value;
                }
            }
        }

        return peak / 255d;
    }
}
