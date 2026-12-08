using System.Windows;
using System.Windows.Media;

namespace TouchPanel.Views.Controls;

/// <summary>
/// Minimal, theme-aware analog clock face (user-requested addition): a thin outer ring, twelve small
/// hour dots, and rounded hour/minute hands in the widget foreground plus an optional second hand in
/// the effective accent. It is a lightweight <see cref="FrameworkElement"/> that draws directly in
/// <see cref="OnRender"/>, so there is no visual-tree churn and no animation timer: WPF redraws only
/// when an <c>AffectsRender</c> property (angle/size/brush) changes.
/// </summary>
/// <remarks>
/// The face uses the smaller of <see cref="FrameworkElement.ActualWidth"/> and
/// <see cref="FrameworkElement.ActualHeight"/>, so it stays square and crisp at any size or DPI. All
/// proportions live in <see cref="AnalogClockLayout"/> and are pure/testable.
/// </remarks>
public sealed class AnalogClock : FrameworkElement
{
    /// <summary>Identifies the <see cref="HourAngle"/> dependency property (degrees clockwise from 12).</summary>
    public static readonly DependencyProperty HourAngleProperty = DependencyProperty.Register(
        nameof(HourAngle),
        typeof(double),
        typeof(AnalogClock),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceAngle));

    /// <summary>Identifies the <see cref="MinuteAngle"/> dependency property (degrees clockwise from 12).</summary>
    public static readonly DependencyProperty MinuteAngleProperty = DependencyProperty.Register(
        nameof(MinuteAngle),
        typeof(double),
        typeof(AnalogClock),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceAngle));

    /// <summary>Identifies the <see cref="SecondAngle"/> dependency property (degrees clockwise from 12).</summary>
    public static readonly DependencyProperty SecondAngleProperty = DependencyProperty.Register(
        nameof(SecondAngle),
        typeof(double),
        typeof(AnalogClock),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceAngle));

    /// <summary>Identifies the <see cref="ShowSecondHand"/> dependency property.</summary>
    public static readonly DependencyProperty ShowSecondHandProperty = DependencyProperty.Register(
        nameof(ShowSecondHand),
        typeof(bool),
        typeof(AnalogClock),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the foreground brush used for the ring, dots and hour/minute hands.</summary>
    public static readonly DependencyProperty ForegroundBrushProperty = DependencyProperty.Register(
        nameof(ForegroundBrush),
        typeof(Brush),
        typeof(AnalogClock),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the accent brush used for the second hand.</summary>
    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush),
        typeof(Brush),
        typeof(AnalogClock),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Identifies the <see cref="FallbackAccentBrush"/> dependency property.</summary>
    public static readonly DependencyProperty FallbackAccentBrushProperty = DependencyProperty.Register(
        nameof(FallbackAccentBrush),
        typeof(Brush),
        typeof(AnalogClock),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Gets or sets the theme accent fallback supplied by the template so the control itself carries
    /// no hard-coded colour; the template binds the effective accent over it.
    /// </summary>
    public Brush? FallbackAccentBrush
    {
        get => (Brush?)GetValue(FallbackAccentBrushProperty);
        set => SetValue(FallbackAccentBrushProperty, value);
    }

    /// <summary>Gets or sets the hour hand angle in degrees clockwise from 12 o'clock.</summary>
    public double HourAngle
    {
        get => (double)GetValue(HourAngleProperty);
        set => SetValue(HourAngleProperty, value);
    }

    /// <summary>Gets or sets the minute hand angle in degrees clockwise from 12 o'clock.</summary>
    public double MinuteAngle
    {
        get => (double)GetValue(MinuteAngleProperty);
        set => SetValue(MinuteAngleProperty, value);
    }

    /// <summary>Gets or sets the second hand angle in degrees clockwise from 12 o'clock.</summary>
    public double SecondAngle
    {
        get => (double)GetValue(SecondAngleProperty);
        set => SetValue(SecondAngleProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether the second hand is drawn.</summary>
    public bool ShowSecondHand
    {
        get => (bool)GetValue(ShowSecondHandProperty);
        set => SetValue(ShowSecondHandProperty, value);
    }

    /// <summary>Gets or sets the foreground brush for the ring, hour dots and hour/minute hands.</summary>
    public Brush? ForegroundBrush
    {
        get => (Brush?)GetValue(ForegroundBrushProperty);
        set => SetValue(ForegroundBrushProperty, value);
    }

    /// <summary>Gets or sets the accent brush for the second hand.</summary>
    public Brush? AccentBrush
    {
        get => (Brush?)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        var diameter = AnalogClockLayout.FaceDiameter(ActualWidth, ActualHeight);
        if (!(diameter > 0))
        {
            return;
        }

        var foreground = ForegroundBrush;
        if (foreground is null)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var center = AnalogClockLayout.SnapToPixels(AnalogClockLayout.Center(ActualWidth, ActualHeight), dpi);
        var faceRadius = diameter / 2d;
        var ringThickness = diameter * AnalogClockLayout.RingThicknessFactor;
        var ringRadius = AnalogClockLayout.SnapLength(faceRadius - (ringThickness / 2d), dpi);

        // Thin outer ring at ~35 % opacity; PushOpacity keeps any theme brush working, not just solids.
        drawingContext.PushOpacity(AnalogClockLayout.RingOpacity);
        drawingContext.DrawEllipse(null, CreatePen(foreground, ringThickness), center, ringRadius, ringRadius);
        drawingContext.Pop();

        // Twelve small hour dots at ~55 % opacity; no numerals, keeping the face minimal.
        var tickRadius = faceRadius * AnalogClockLayout.TickRadiusFactor;
        var tickDiameter = diameter * AnalogClockLayout.TickDotDiameterFactor;
        drawingContext.PushOpacity(AnalogClockLayout.TickOpacity);
        for (var index = 0; index < AnalogClockLayout.TickCount; index++)
        {
            var tickCenter = AnalogClockLayout.PointAt(center, tickRadius, index * 30d);
            drawingContext.DrawEllipse(foreground, null, tickCenter, tickDiameter / 2d, tickDiameter / 2d);
        }

        drawingContext.Pop();

        DrawHand(
            drawingContext,
            foreground,
            center,
            faceRadius * AnalogClockLayout.HourHandLengthFactor,
            diameter * AnalogClockLayout.HourHandThicknessFactor,
            HourAngle);

        DrawHand(
            drawingContext,
            foreground,
            center,
            faceRadius * AnalogClockLayout.MinuteHandLengthFactor,
            diameter * AnalogClockLayout.MinuteHandThicknessFactor,
            MinuteAngle);

        var accent = AccentBrush;
        if (ShowSecondHand && accent is not null)
        {
            DrawHand(
                drawingContext,
                accent,
                center,
                faceRadius * AnalogClockLayout.SecondHandLengthFactor,
                diameter * AnalogClockLayout.SecondHandThicknessFactor,
                SecondAngle);
        }

        // Small centre dot in the foreground covers the hand roots and completes the face.
        var centreRadius = diameter * AnalogClockLayout.CentreDotDiameterFactor / 2d;
        drawingContext.DrawEllipse(foreground, null, center, centreRadius, centreRadius);
    }

    private static void DrawHand(
        DrawingContext drawingContext,
        Brush brush,
        Point center,
        double length,
        double thickness,
        double angle)
    {
        var tip = AnalogClockLayout.PointAt(center, length, angle);
        drawingContext.DrawLine(CreatePen(brush, thickness), center, tip);
    }

    private static Pen CreatePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        if (pen.CanFreeze)
        {
            pen.Freeze();
        }

        return pen;
    }

    private static object CoerceAngle(DependencyObject d, object baseValue)
    {
        var value = (double)baseValue;
        if (!double.IsFinite(value))
        {
            return 0d;
        }

        var normalized = value % 360d;
        return normalized < 0 ? normalized + 360d : normalized;
    }
}

/// <summary>
/// Pure, unit-testable proportions and geometry for <see cref="AnalogClock"/>. All face measurements
/// are fractions of the face diameter, so the same ratios hold at 120, 200, 300 DIP or any DPI.
/// </summary>
internal static class AnalogClockLayout
{
    /// <summary>Outer ring stroke width as a fraction of the face diameter (~1.5/180).</summary>
    public const double RingThicknessFactor = 1.5 / 180d;

    /// <summary>Outer ring opacity.</summary>
    public const double RingOpacity = 0.35;

    /// <summary>Hour tick dot diameter as a fraction of the face diameter.</summary>
    public const double TickDotDiameterFactor = 2.0 / 180d;

    /// <summary>Radius of the hour tick dots as a fraction of the face radius.</summary>
    public const double TickRadiusFactor = 0.86;

    /// <summary>Hour tick dot opacity.</summary>
    public const double TickOpacity = 0.55;

    /// <summary>Number of hour tick dots (one per hour).</summary>
    public const int TickCount = 12;

    /// <summary>Hour hand length as a fraction of the face radius.</summary>
    public const double HourHandLengthFactor = 0.48;

    /// <summary>Hour hand width as a fraction of the face diameter (~2.6/180).</summary>
    public const double HourHandThicknessFactor = 2.6 / 180d;

    /// <summary>Minute hand length as a fraction of the face radius.</summary>
    public const double MinuteHandLengthFactor = 0.72;

    /// <summary>Minute hand width as a fraction of the face diameter (~1.8/180).</summary>
    public const double MinuteHandThicknessFactor = 1.8 / 180d;

    /// <summary>Second hand length as a fraction of the face radius.</summary>
    public const double SecondHandLengthFactor = 0.82;

    /// <summary>Second hand width as a fraction of the face diameter (~1.0/180).</summary>
    public const double SecondHandThicknessFactor = 1.0 / 180d;

    /// <summary>Centre dot diameter as a fraction of the face diameter (~2.5/180).</summary>
    public const double CentreDotDiameterFactor = 2.5 / 180d;

    /// <summary>Returns the square face diameter for the available size (the smaller dimension).</summary>
    public static double FaceDiameter(double width, double height)
    {
        if (!(width > 0) || !(height > 0))
        {
            return 0d;
        }

        return Math.Min(width, height);
    }

    /// <summary>Returns the face centre for the available size.</summary>
    public static Point Center(double width, double height) => new(width / 2d, height / 2d);

    /// <summary>
    /// Returns the point at <paramref name="radius"/> from <paramref name="center"/> where
    /// <c>0°</c> is 12 o'clock and positive angles run clockwise.
    /// </summary>
    public static Point PointAt(Point center, double radius, double angleDegrees)
    {
        var radians = angleDegrees * Math.PI / 180d;
        return new Point(
            center.X + (radius * Math.Sin(radians)),
            center.Y - (radius * Math.Cos(radians)));
    }

    /// <summary>Snaps a length to the device-pixel grid so strokes stay crisp.</summary>
    public static double SnapLength(double value, DpiScale dpi)
    {
        var scale = dpi.DpiScaleX;
        return scale > 0 ? Math.Round(value * scale) / scale : value;
    }

    /// <summary>Snaps a point to the device-pixel grid so the centre dot stays crisp.</summary>
    public static Point SnapToPixels(Point point, DpiScale dpi)
    {
        var scaleX = dpi.DpiScaleX;
        var scaleY = dpi.DpiScaleY;
        return new Point(
            scaleX > 0 ? Math.Round(point.X * scaleX) / scaleX : point.X,
            scaleY > 0 ? Math.Round(point.Y * scaleY) / scaleY : point.Y);
    }
}
