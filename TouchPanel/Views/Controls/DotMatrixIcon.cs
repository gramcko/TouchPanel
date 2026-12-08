using System.Windows;
using System.Windows.Media;

namespace TouchPanel.Views.Controls;

/// <summary>
/// Draws a row-major on/off pattern as circular dots filling the element's box (user-requested
/// Nothing dot-matrix widget icons). The element is purely presentational: the pattern and its
/// per-cell coverage are produced once per icon identity/size by <see cref="WidgetIconPresenter"/>
/// and cached there, while this renderer only draws. Coverage is mapped to a dot radius at draw
/// time, so partially covered cells stay visible as smaller dots and thin strokes keep their shape.
/// The brush is read at draw time too, so a foreground/theme colour change repaints the existing
/// dots without re-sampling the icon.
/// </summary>
public sealed class DotMatrixIcon : FrameworkElement
{
    /// <summary>
    /// Dot radius ratio used when no per-cell coverage is supplied (legacy/manual patterns). The
    /// normal path maps coverage through <see cref="DotPatternBuilder.DotRadiusRatio"/> instead.
    /// </summary>
    public const double FallbackDotRadiusRatio = 0.38;

    /// <summary>Identifies the <see cref="Pattern"/> dependency property.</summary>
    public static readonly DependencyProperty PatternProperty = DependencyProperty.Register(
        nameof(Pattern),
        typeof(bool[]),
        typeof(DotMatrixIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Coverage"/> dependency property.</summary>
    public static readonly DependencyProperty CoverageProperty = DependencyProperty.Register(
        nameof(Coverage),
        typeof(double[]),
        typeof(DotMatrixIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="Brush"/> dependency property.</summary>
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush),
        typeof(Brush),
        typeof(DotMatrixIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Gets or sets the row-major dot pattern (one entry per cell of the grid). A null, empty, or
    /// non-square pattern renders nothing.
    /// </summary>
    public bool[]? Pattern
    {
        get => (bool[]?)GetValue(PatternProperty);
        set => SetValue(PatternProperty, value);
    }

    /// <summary>
    /// Gets or sets the row-major 0..1 coverage per cell (same length as <see cref="Pattern"/>).
    /// When omitted or mismatched, every drawn dot uses <see cref="FallbackDotRadiusRatio"/>.
    /// </summary>
    public double[]? Coverage
    {
        get => (double[]?)GetValue(CoverageProperty);
        set => SetValue(CoverageProperty, value);
    }

    /// <summary>Gets or sets the brush used for every dot; read at draw time.</summary>
    public Brush? Brush
    {
        get => (Brush?)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    /// <summary>Gets the number of dots the current pattern draws; used by tests.</summary>
    internal int DrawnDotCount
    {
        get
        {
            if (Pattern is not { } pattern)
            {
                return 0;
            }

            var count = 0;
            foreach (var covered in pattern)
            {
                if (covered)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        if (Pattern is not { Length: > 0 } pattern || Brush is not { } brush)
        {
            return;
        }

        var gridSize = (int)Math.Round(Math.Sqrt(pattern.Length));
        if (gridSize < 2 || gridSize * gridSize != pattern.Length)
        {
            return;
        }

        var width = ActualWidth;
        var height = ActualHeight;
        if (!(width > 0d) || !(height > 0d))
        {
            return;
        }

        var cellWidth = width / gridSize;
        var cellHeight = height / gridSize;
        var cellExtent = Math.Min(cellWidth, cellHeight);
        var coverage = Coverage is { } cells && cells.Length == pattern.Length ? cells : null;

        for (var row = 0; row < gridSize; row++)
        {
            for (var column = 0; column < gridSize; column++)
            {
                var index = (row * gridSize) + column;
                if (!pattern[index])
                {
                    continue;
                }

                var ratio = coverage is null
                    ? FallbackDotRadiusRatio
                    : DotPatternBuilder.DotRadiusRatio(coverage[index]);
                if (!(ratio > 0d))
                {
                    continue;
                }

                var center = new Point(
                    (column + 0.5d) * cellWidth,
                    (row + 0.5d) * cellHeight);
                var radius = cellExtent * ratio;
                drawingContext.DrawEllipse(brush, pen: null, center, radius, radius);
            }
        }
    }
}
