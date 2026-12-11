using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TouchPanel.Config;

namespace TouchPanel.Views.Controls;

/// <summary>
/// Reusable icon presenter for widget icons (user-requested brand and line-art icons): renders the
/// existing Segoe MDL2 glyph for a font icon id, a filled monochrome vector <see cref="Path"/> for a
/// brand id, or a stroked line-art <see cref="Path"/> for an id that declares a stroke style. The
/// control owns only presentation; icon-id resolution stays in
/// <see cref="TouchPanel.Config.WidgetIconResolver"/>, so the same presenter works for the widget
/// <c>Icon</c>, the label icon, the inline picker tiles, and the collapsed picker header.
/// </summary>
/// <remarks>
/// <para>Filled vectors are sized to <c>IconSize * 0.82</c> and vertically centred in the square
/// glyph box. A solid 24x24 path reads optically heavier than a font glyph at the same nominal size,
/// so the inset keeps the visual weight consistent and preserves the surrounding layout.</para>
/// <para>Stroke vectors use the full icon box and a pen width of
/// <c>IconSize * StrokeUnits / 24</c> (the catalog default is 2 units, ~8% of the box), with round
/// caps and joins so the line art matches the MDL2 glyph weight. The <c>outline</c> icon pack
/// presents filled silhouettes that way too (<see cref="IsOutline"/>); the <c>duotone</c> pack mutes
/// the smooth rendering through <see cref="IconOpacity"/>. The dot-matrix variant is enabled either
/// by the theme-scoped Nothing flag (<see cref="DotIcons"/>) or by the <c>dots</c> icon pack
/// (<see cref="IconUseDots"/>), so the same sampled rendering works in every theme.</para>
/// <para><see cref="Foreground"/> inherits from the containing control, exactly like the
/// <see cref="TextBlock"/> it replaces, so the widget's normal foreground (or a per-widget
/// override layered by the templates) fills both representation types.</para>
/// </remarks>
public partial class WidgetIconPresenter : UserControl
{
    /// <summary>Fraction of the glyph box occupied by a filled vector path, keeping optical weight matched.</summary>
    public const double VectorScale = 0.82;

    /// <summary>The coordinate box the catalog vector paths are authored in.</summary>
    public const double StrokeViewbox = 24d;

    /// <summary>Fallback stroke width in viewbox units when a stroked icon omits a positive value.</summary>
    public const double DefaultStrokeUnits = 2d;

    /// <summary>Dots per side of the Nothing dot-matrix rendering (an 11x11 grid).</summary>
    public const int DotGridSize = DotPatternBuilder.DefaultGridSize;

    /// <summary>Minimum cell coverage for a dot (28%).</summary>
    public const double DotCoverageThreshold = DotPatternBuilder.DefaultThreshold;

    /// <summary>Supersampling factor used when rasterizing the smooth icon for coverage sampling.</summary>
    internal const double DotSupersample = 4d;

    /// <summary>Upper bound on cached patterns per presenter; icons alternate rarely, this is ample.</summary>
    private const int MaxCachedPatterns = 8;

    private const string Mdl2FontName = "Segoe MDL2 Assets";

    private readonly Dictionary<string, DotPatternSample> _dotPatterns = new(StringComparer.Ordinal);
    private int _dotPatternSampleCount;

    /// <summary>Identifies the <see cref="Glyph"/> dependency property.</summary>
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph),
        typeof(string),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(null, OnVisualChanged));

    /// <summary>Identifies the <see cref="PathData"/> dependency property.</summary>
    public static readonly DependencyProperty PathDataProperty = DependencyProperty.Register(
        nameof(PathData),
        typeof(string),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(null, OnVisualChanged));

    /// <summary>Identifies the <see cref="Stroke"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke),
        typeof(bool),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(false, OnVisualChanged));

    /// <summary>Identifies the <see cref="StrokeUnits"/> dependency property.</summary>
    public static readonly DependencyProperty StrokeUnitsProperty = DependencyProperty.Register(
        nameof(StrokeUnits),
        typeof(double),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(0d, OnVisualChanged));

    /// <summary>Identifies the <see cref="IconSize"/> dependency property.</summary>
    public static readonly DependencyProperty IconSizeProperty = DependencyProperty.Register(
        nameof(IconSize),
        typeof(double),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(20d, OnVisualChanged));

    /// <summary>Identifies the <see cref="DotIcons"/> dependency property.</summary>
    public static readonly DependencyProperty DotIconsProperty = DependencyProperty.Register(
        nameof(DotIcons),
        typeof(bool),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(false, OnVisualChanged));

    /// <summary>Identifies the <see cref="IconUseDots"/> dependency property.</summary>
    public static readonly DependencyProperty IconUseDotsProperty = DependencyProperty.Register(
        nameof(IconUseDots),
        typeof(bool),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(false, OnVisualChanged));

    /// <summary>Identifies the <see cref="IsOutline"/> dependency property.</summary>
    public static readonly DependencyProperty IsOutlineProperty = DependencyProperty.Register(
        nameof(IsOutline),
        typeof(bool),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(false, OnVisualChanged));

    /// <summary>Identifies the <see cref="IconOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty IconOpacityProperty = DependencyProperty.Register(
        nameof(IconOpacity),
        typeof(double),
        typeof(WidgetIconPresenter),
        new PropertyMetadata(1d, OnVisualChanged));

    /// <summary>Initializes a new instance of the <see cref="WidgetIconPresenter"/> class.</summary>
    public WidgetIconPresenter()
    {
        InitializeComponent();

        // Theme-scoped flag (Nothing themes only). A dynamic reference lets a live theme swap flip
        // the rendering without recreating the presenter; a missing key simply leaves the DP default
        // (false = smooth icons) and never throws.
        SetResourceReference(DotIconsProperty, "DotIcons");

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        UpdateVisual();
    }

    static WidgetIconPresenter()
    {
        // The replaced TextBlocks inherited Foreground from the widget; make the presenter's
        // own Foreground inherit too so glyph and vector receive the same brush.
        ForegroundProperty.OverrideMetadata(
            typeof(WidgetIconPresenter),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));
    }

    /// <summary>Gets or sets the MDL2 glyph to render, or <see langword="null"/> for a vector icon.</summary>
    public string? Glyph
    {
        get => (string?)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    /// <summary>Gets or sets the vector path data to render, or <see langword="null"/> for a glyph icon.</summary>
    public string? PathData
    {
        get => (string?)GetValue(PathDataProperty);
        set => SetValue(PathDataProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the vector path is line art drawn with a stroked outline instead of a
    /// filled shape. Filled brand vectors keep <see langword="false"/>.
    /// </summary>
    public bool Stroke
    {
        get => (bool)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>
    /// Gets or sets the stroke pen width in the 24-unit catalog viewbox. Values that are not
    /// finite/positive fall back to <see cref="DefaultStrokeUnits"/> for a stroked icon.
    /// </summary>
    public double StrokeUnits
    {
        get => (double)GetValue(StrokeUnitsProperty);
        set => SetValue(StrokeUnitsProperty, value);
    }

    /// <summary>
    /// Gets or sets the square glyph box size in DIPs (font size for a glyph, the outer box for a
    /// vector). Values that are not finite/positive fall back to 20 DIP.
    /// </summary>
    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the icon renders as the Nothing dot-matrix variant instead of the smooth
    /// glyph/vector. Bound to the theme-scoped <c>DotIcons</c> flag; a missing resource keeps the
    /// default <see langword="false"/> (smooth) and never throws.
    /// </summary>
    public bool DotIcons
    {
        get => (bool)GetValue(DotIconsProperty);
        set => SetValue(DotIconsProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the active icon pack selects the dot-matrix rendering (the <c>dots</c>
    /// style pack). Combined with the theme-scoped <see cref="DotIcons"/> flag: either one enables
    /// dots, so the pack works in every theme while Nothing themes keep their current behaviour.
    /// </summary>
    public bool IconUseDots
    {
        get => (bool)GetValue(IconUseDotsProperty);
        set => SetValue(IconUseDotsProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the active icon pack presents the vector as a stroked outline. A filled
    /// brand silhouette becomes a hollow 1.6-unit outline; line-art vectors keep their stroke.
    /// </summary>
    public bool IsOutline
    {
        get => (bool)GetValue(IsOutlineProperty);
        set => SetValue(IsOutlineProperty, value);
    }

    /// <summary>
    /// Gets or sets the opacity applied to the smooth icon rendering (the <c>duotone</c> pack uses
    /// <c>0.72</c>). The dot-matrix sampler bakes the same opacity into the sampled pattern.
    /// </summary>
    public double IconOpacity
    {
        get => (double)GetValue(IconOpacityProperty);
        set => SetValue(IconOpacityProperty, value);
    }

    /// <summary>Gets the number of actual icon rasterizations performed (cache misses); used by tests.</summary>
    internal int DotPatternSampleCount => _dotPatternSampleCount;

    /// <summary>Gets the number of cached dot patterns currently held; used by tests.</summary>
    internal int DotPatternCacheCount => _dotPatterns.Count;

    /// <summary>Gets the dot layer for assertions about the rendered pattern; used by tests.</summary>
    internal DotMatrixIcon? DotMatrixForTest => DotMatrix;

    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((WidgetIconPresenter)d).UpdateVisual();

    private void UpdateVisual()
    {
        if (GlyphText is null || VectorPath is null || StrokePath is null || IconBox is null || DotMatrix is null)
        {
            // The change callback can run from a property set before InitializeComponent.
            return;
        }

        var size = double.IsFinite(IconSize) && IconSize > 0 ? IconSize : 20d;
        var useDots = IconUseDots || DotIcons;
        var hasGlyph = !string.IsNullOrEmpty(Glyph);
        var opacity = EffectiveOpacity;

        IconBox.Width = size;
        IconBox.Height = size;

        // The pack presentation mutes smooth rendering; the dot-matrix sampler bakes the same value
        // into its coverage so dotted icons change with the pack too.
        GlyphText.Opacity = opacity;
        VectorPath.Opacity = opacity;
        StrokePath.Opacity = opacity;

        GlyphText.FontSize = size;
        GlyphText.Text = Glyph ?? string.Empty;
        GlyphText.Visibility = !useDots && hasGlyph ? Visibility.Visible : Visibility.Collapsed;

        Geometry? geometry = null;
        if (!string.IsNullOrEmpty(PathData))
        {
            try
            {
                geometry = Geometry.Parse(PathData);
            }
            catch (FormatException)
            {
                // Defensive: catalog path data is trusted, but a malformed value must never crash a
                // template; the box simply renders nothing.
                geometry = null;
            }
        }

        // Outline presentation turns a filled brand silhouette into line art; catalog line-art
        // icons are already stroked and stay that way.
        var useStroke = geometry is not null && (Stroke || IsOutline);

        // Filled vector (brand icons): unchanged 82% inset, filled with the widget foreground.
        VectorPath.Data = useStroke ? null : geometry;
        VectorPath.Visibility = !useDots && geometry is not null && !useStroke
            ? Visibility.Visible
            : Visibility.Collapsed;
        VectorPath.Width = size * VectorScale;
        VectorPath.Height = size * VectorScale;

        // Line-art vector: full box, explicit stroke and thickness scaled to the icon size.
        StrokePath.Data = useStroke ? geometry : null;
        StrokePath.Visibility = !useDots && useStroke ? Visibility.Visible : Visibility.Collapsed;
        StrokePath.Width = size;
        StrokePath.Height = size;
        if (useStroke)
        {
            var units = EffectiveStrokeUnits;
            StrokePath.StrokeThickness = size * (units / StrokeViewbox);
            StrokePath.StrokeStartLineCap = PenLineCap.Round;
            StrokePath.StrokeEndLineCap = PenLineCap.Round;
            StrokePath.StrokeLineJoin = PenLineJoin.Round;
        }
        else
        {
            StrokePath.StrokeThickness = 0;
        }

        // Dot-matrix variant (Nothing theme flag or dots pack): the smooth rendering is hidden and
        // the sampled pattern is drawn in the same square box. A colour-only change never reaches
        // this branch, so existing dots simply repaint with the new foreground brush.
        DotMatrix.Width = size;
        DotMatrix.Height = size;
        if (useDots)
        {
            var sample = GetDotPattern(size);
            DotMatrix.Pattern = sample.Pattern;
            DotMatrix.Coverage = sample.Coverage;
            DotMatrix.Visibility = Visibility.Visible;
        }
        else
        {
            DotMatrix.Pattern = null;
            DotMatrix.Coverage = null;
            DotMatrix.Visibility = Visibility.Collapsed;
        }
    }

    private DotPatternSample GetDotPattern(double size)
    {
        var key = DotPatternKey(size);
        if (_dotPatterns.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var sample = SampleDotPattern(size);
        _dotPatternSampleCount++;

        if (_dotPatterns.Count >= MaxCachedPatterns)
        {
            _dotPatterns.Clear();
        }

        _dotPatterns[key] = sample;
        return sample;
    }

    private double EffectiveOpacity =>
        double.IsFinite(IconOpacity) ? Math.Clamp(IconOpacity, 0d, 1d) : 1d;

    private double EffectiveStrokeUnits =>
        double.IsFinite(StrokeUnits) && StrokeUnits > 0
            ? StrokeUnits
            : IsOutline
                ? IconPackPresentation.OutlineStrokeUnits
                : DefaultStrokeUnits;

    private string DotPatternKey(double size)
    {
        // The presentation is part of the cache identity: the same path sampled as a solid fill, a
        // hollow outline, or a muted duotone produces different dot coverage. The dot flags are part
        // of the key too, so a pack/theme switch never reuses a pattern sampled under other flags.
        var units = EffectiveStrokeUnits;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Glyph}\u001f{PathData}\u001f{(Stroke ? 's' : 'f')}\u001f{(IsOutline ? 'o' : 'i')}\u001f{(IconUseDots ? 'p' : 'n')}\u001f{(DotIcons ? 't' : 'h')}\u001f{EffectiveOpacity:0.###}\u001f{units:0.###}\u001f{size:0.###}");
    }

    private DotPatternSample SampleDotPattern(double size)
    {
        // Small supersampled offscreen raster of exactly the current icon rendering. The bitmap is
        // discarded immediately; only the compact on/off pattern and its per-cell coverage are cached.
        var pixels = Math.Clamp((int)Math.Ceiling(size * DotSupersample), 16, 384);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(pixels / size, pixels / size));
            DrawDotSource(context, size);
            context.Pop();
        }

        var bitmap = new RenderTargetBitmap(pixels, pixels, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var stride = pixels * 4;
        var bgra = new byte[pixels * pixels * 4];
        bitmap.CopyPixels(bgra, stride, 0);

        var alpha = new byte[pixels * pixels];
        for (var index = 0; index < alpha.Length; index++)
        {
            alpha[index] = bgra[(index * 4) + 3];
        }

        var coverage = DotPatternBuilder.MeasureCoverage(alpha, pixels, pixels, DotGridSize);
        var pattern = DotPatternBuilder.Build(coverage, DotGridSize, DotCoverageThreshold);
        return new DotPatternSample(pattern, coverage);
    }

    private void DrawDotSource(DrawingContext context, double size)
    {
        // Sample the presented variant, not the raw icon: duotone opacity lowers cell coverage and
        // the outline presentation changes which cells are touched.
        var opacity = EffectiveOpacity;
        if (opacity < 1d)
        {
            context.PushOpacity(opacity);
        }

        try
        {
            DrawDotSourceCore(context, size);
        }
        finally
        {
            if (opacity < 1d)
            {
                context.Pop();
            }
        }
    }

    private void DrawDotSourceCore(DrawingContext context, double size)
    {
        if (!string.IsNullOrEmpty(Glyph))
        {
            var typeface = new Typeface(
                new FontFamily(Mdl2FontName),
                FontStyles.Normal,
                FontWeights.Normal,
                FontStretches.Normal);
            var text = new FormattedText(
                Glyph,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                typeface,
                size,
                Brushes.White,
                pixelsPerDip: 1.0);

            // Match the TextBlock layout: centre the formatted line box in the square glyph box.
            context.DrawText(
                text,
                new Point((size - text.Width) / 2d, (size - text.Height) / 2d));
        }

        if (!TryParseGeometry(PathData, out var geometry))
        {
            return;
        }

        var bounds = geometry.Bounds;
        if (bounds.IsEmpty || bounds.Width <= 0d || bounds.Height <= 0d)
        {
            return;
        }

        if (Stroke || IsOutline)
        {
            var scale = Math.Min(size / bounds.Width, size / bounds.Height);
            var units = EffectiveStrokeUnits;

            // Path.StrokeThickness is applied after the uniform stretch, so convert the requested
            // output width back into the geometry's pre-transform units.
            var pen = new Pen(Brushes.White, size * (units / StrokeViewbox) / scale)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            };

            context.PushTransform(CreateCenteredTransform(bounds, scale, size));
            context.DrawGeometry(brush: null, pen, geometry);
            context.Pop();
            return;
        }

        var target = size * VectorScale;
        var filledScale = Math.Min(target / bounds.Width, target / bounds.Height);
        context.PushTransform(CreateCenteredTransform(bounds, filledScale, size));
        context.DrawGeometry(Brushes.White, pen: null, geometry);
        context.Pop();
    }

    private static Transform CreateCenteredTransform(Rect bounds, double scale, double boxSize) =>
        new MatrixTransform(
            scale,
            0d,
            0d,
            scale,
            ((boxSize - (bounds.Width * scale)) / 2d) - (bounds.X * scale),
            ((boxSize - (bounds.Height * scale)) / 2d) - (bounds.Y * scale));

    private static bool TryParseGeometry(string? pathData, out Geometry geometry)
    {
        geometry = null!;
        if (string.IsNullOrEmpty(pathData))
        {
            return false;
        }

        try
        {
            geometry = Geometry.Parse(pathData);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // A control that was unloaded had its pattern cache cleared; rebuild it for the live theme
        // or for the dots icon pack.
        if (DotIcons || IconUseDots)
        {
            UpdateVisual();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        // Release the cached patterns with the control (page cache eviction/discard); disposed pages
        // must not keep icon rasters or patterns alive.
        _dotPatterns.Clear();
        if (DotMatrix is not null)
        {
            DotMatrix.Pattern = null;
            DotMatrix.Coverage = null;
        }
    }

    /// <summary>One cached sampling result: the on/off mask and the per-cell coverage behind it.</summary>
    private sealed record DotPatternSample(bool[] Pattern, double[] Coverage);
}
