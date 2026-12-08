using System.Globalization;
using Serilog;
using TouchPanel.Config;
using TouchPanel.Services.Time;

namespace TouchPanel.ViewModels;

/// <summary>
/// Clock widget view model (RF-046/M3-RF-462/463): a display-only local time/date driven by a
/// preset <see cref="ClockMode"/> or an optional bounded custom format. The displayed text is
/// recomputed by a single <see cref="TimeProvider"/> timer that fires exactly on the next boundary
/// (the next whole minute, or the next whole second when the effective format contains a real
/// seconds/sub-second specifier), and the boundary is recomputed after every tick and whenever the
/// injected <see cref="IClockStateSource"/> reports a clock/time-zone/power/session change.
/// </summary>
/// <remarks>
/// <para><b>Cadence (M3-RF-463/M3-RNF-131).</b> The refresh rate is decided once per effective
/// format by <see cref="ClockFormat.RequiresPerSecondRefresh(string)"/>; the <c>t</c>/<c>tt</c>
/// AM/PM designators never force per-second updates and escaped/quoted literals are ignored. No
/// idle busy loop and no animation run, and the widget raises a change notification only when the
/// displayed text actually changes.</para>
/// <para><b>Determinism (M3-RNF-133).</b> The display culture is pinned at construction and the
/// time zone is read through the injected <see cref="TimeProvider"/> (or an explicit override), so
/// tests are fully deterministic. A timer or format failure degrades to the last-valid label and
/// logs; it never crashes the page (RF-012/M3-RNF-138).</para>
/// </remarks>
public sealed class ClockWidgetViewModel : WidgetViewModelBase
{
    /// <summary>
    /// The hero time's font size in DIPs when no per-widget <see cref="WidgetViewModelBase.FontSize"/>
    /// override exists (the Clock template's historical size, 34 DIP).
    /// </summary>
    public const double DefaultHeroFontSize = 34;

    /// <summary>
    /// Dot diameter as a fraction of the hero font size, measured from a rendered Doto Rounded
    /// digit dot at 340 DIP with the synthetic Bold weight the Clock uses (25x24 px over 340 DIP,
    /// ~0.072 em). The colon dots use it so they match the 5x7 digit dots at every size.
    /// </summary>
    private const double ColonDotDiameterFactor = 0.072;

    /// <summary>
    /// Edge-to-edge gap between the two colon dots as a fraction of the hero font size. The Doto
    /// digit grid pitch is 0.1 em; the colon dots sit four rows apart (four pitches centre-to-centre,
    /// symmetric about the middle row), so the edge gap is 0.4 - 0.072 = ~0.328 em.
    /// </summary>
    private const double ColonDotGapFactor = 0.33;

    /// <summary>
    /// Width of the colon's layout slot as a fraction of the hero font size. Doto Rounded's colon
    /// cell advances ~0.62 em; reserving the same slot keeps the hours/minutes alignment exactly as
    /// the old text colon did while the dots themselves shrink to the digit-dot size.
    /// </summary>
    private const double ColonSlotWidthFactor = 0.62;

    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly CultureInfo _culture;
    private readonly TimeZoneInfo? _timeZone;
    private readonly IClockStateSource? _clockStateSource;
    private ClockMode _mode;
    private string? _configuredFormat;
    private string _effectiveFormat = string.Empty;
    private bool _perSecond;
    private string _displayText = string.Empty;
    private ITimer? _timer;
    private bool _blinkColon;
    private bool _colonVisible = true;
    private ITimer? _blinkTimer;
    private ClockStyle _clockStyle;
    private bool _showSecondHand;
    private double _hourAngle;
    private double _minuteAngle;
    private double _secondAngle;
    private bool _formatWarningLogged;
    private bool _tickFailureLogged;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ClockWidgetViewModel"/> class, resolves the
    /// effective format, displays the current instant, and schedules the first boundary tick.
    /// </summary>
    /// <param name="config">The validated clock config; must not be <see langword="null"/>.</param>
    /// <param name="clockStateSource">The OS clock/state seam; <see langword="null"/> disables event-driven recomputation.</param>
    /// <param name="timeProvider">The clock/timer source; defaults to <see cref="TimeProvider.System"/>.</param>
    /// <param name="dispatch">UI-thread marshalling delegate; <see langword="null"/> runs inline (tests).</param>
    /// <param name="logger">Logger for invalid-format and timer-failure notices.</param>
    /// <param name="culture">
    /// An explicit pinned display culture (tests); when set it wins over
    /// <paramref name="clockCulture"/>. Prefer <paramref name="clockCulture"/> in production so the
    /// validator and the widget share the one canonical source (M4-RF-951).
    /// </param>
    /// <param name="timeZone">An explicit display time zone; <see langword="null"/> uses the provider's local zone.</param>
    /// <param name="clockCulture">
    /// The canonical Clock culture source (M4-RF-951) supplied by the composition root; when
    /// <see langword="null"/> (and no explicit <paramref name="culture"/> is given) the process
    /// default <see cref="ClockCultureSource.Default"/> is used, matching the validator's fallback.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="config"/> is <see langword="null"/>.</exception>
    public ClockWidgetViewModel(
        ClockWidgetConfig config,
        IClockStateSource? clockStateSource = null,
        TimeProvider? timeProvider = null,
        Action<Action>? dispatch = null,
        ILogger? logger = null,
        CultureInfo? culture = null,
        TimeZoneInfo? timeZone = null,
        IClockCultureSource? clockCulture = null)
        : base(config, WidgetTemplateKeys.Clock, actionExecutor: null, timeProvider, dispatch, logger)
    {
        ArgumentNullException.ThrowIfNull(config);

        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? Log.Logger;
        _culture = culture ?? clockCulture?.Culture ?? ClockCultureSource.Default.Culture;
        _timeZone = timeZone;
        _clockStateSource = clockStateSource;
        _mode = config.Mode;
        _configuredFormat = config.Format;
        _blinkColon = config.BlinkColon;
        _clockStyle = NormalizeStyle(config.ClockStyle);
        _showSecondHand = config.ShowSecondHand;

        RecomputeFormat();

        try
        {
            UpdateText();
        }
        catch (Exception exception)
        {
            LogTickFailure(exception);
        }

        if (clockStateSource is not null)
        {
            clockStateSource.StateChanged += OnClockStateChanged;
        }

        ScheduleNext();
        SyncBlinkTimer();
    }

    /// <summary>Gets the current display text (local time/date formatted with the effective format).</summary>
    public string DisplayText => _displayText;

    /// <summary>
    /// Gets the part of <see cref="DisplayText"/> before the first colon (the hours in a time
    /// format), or the whole text when the effective format has no colon (for example a date).
    /// </summary>
    public string HoursText
    {
        get
        {
            var colon = _displayText.IndexOf(':');
            return colon < 0 ? _displayText : _displayText[..colon];
        }
    }

    /// <summary>
    /// Gets the single-colon separator rendered as its own element so it can blink, or an empty
    /// string when the effective format has no colon. <see cref="HoursText"/> + <see cref="ColonText"/>
    /// + <see cref="MinutesText"/> always equals <see cref="DisplayText"/>.
    /// </summary>
    public string ColonText => _displayText.Contains(':') ? ":" : string.Empty;

    /// <summary>
    /// Gets the part of <see cref="DisplayText"/> after the first colon (the minutes, including any
    /// trailing seconds/designator), or an empty string when the effective format has no colon.
    /// <see cref="HoursText"/> + <see cref="ColonText"/> + <see cref="MinutesText"/> always equals
    /// <see cref="DisplayText"/>.
    /// </summary>
    public string MinutesText
    {
        get
        {
            var colon = _displayText.IndexOf(':');
            return colon < 0 ? string.Empty : _displayText[(colon + 1)..];
        }
    }

    /// <summary>
    /// Gets a value indicating whether the user option to blink the colon is enabled. Defaults to
    /// <see langword="true"/> for new and older configurations.
    /// </summary>
    public bool BlinkColon => _blinkColon;

    /// <summary>
    /// Gets a value indicating whether the colon element is currently painted. It toggles once per
    /// second while <see cref="BlinkColon"/> is enabled and is always visible when it is disabled.
    /// </summary>
    public bool ColonVisible => _colonVisible;

    /// <summary>
    /// Gets a value indicating whether the displayed text contains a colon separator. Date-only
    /// formats do not, so the custom colon dots are collapsed instead of floating beside the date.
    /// </summary>
    public bool HasColon => _displayText.Contains(':');

    /// <summary>Gets the configured clock face style (user-requested addition).</summary>
    public ClockStyle ClockStyle => _clockStyle;

    /// <summary>Gets a value indicating whether the analog face is active.</summary>
    public bool IsAnalog => _clockStyle == ClockStyle.Analog;

    /// <summary>Gets a value indicating whether the digital text face is active.</summary>
    public bool IsDigital => _clockStyle == ClockStyle.Digital;

    /// <summary>
    /// Gets a value indicating whether the analog face draws its second hand (user-requested
    /// addition). Ignored in digital mode.
    /// </summary>
    public bool ShowSecondHand => _showSecondHand;

    /// <summary>
    /// Gets the hour hand angle in degrees clockwise from 12 o'clock, including the minute and second
    /// fraction (user-requested addition).
    /// </summary>
    public double HourAngle => _hourAngle;

    /// <summary>
    /// Gets the minute hand angle in degrees clockwise from 12 o'clock, including the second fraction
    /// (user-requested addition).
    /// </summary>
    public double MinuteAngle => _minuteAngle;

    /// <summary>
    /// Gets the second hand angle in degrees clockwise from 12 o'clock, or <c>0</c> when the second
    /// hand is hidden (user-requested addition).
    /// </summary>
    public double SecondAngle => _secondAngle;

    /// <summary>
    /// Gets the hero time's effective font size in DIPs: the per-widget <see cref="WidgetViewModelBase.FontSize"/>
    /// override when present, otherwise <see cref="DefaultHeroFontSize"/> (34 DIP).
    /// </summary>
    public double HeroFontSize => FontSize ?? DefaultHeroFontSize;

    /// <summary>
    /// Gets the rendered diameter of one colon dot in DIPs, scaled from <see cref="HeroFontSize"/> to
    /// match the Doto Rounded digit dots (user-requested addition).
    /// </summary>
    public double ColonDotDiameter => HeroFontSize * ColonDotDiameterFactor;

    /// <summary>
    /// Gets the edge-to-edge gap between the two colon dots in DIPs, scaled from
    /// <see cref="HeroFontSize"/> so the pair keeps the digit rows' spacing (user-requested addition).
    /// </summary>
    public double ColonDotGap => HeroFontSize * ColonDotGapFactor;

    /// <summary>
    /// Gets the layout width reserved for the colon in DIPs, matching the old Doto colon cell
    /// advance so hours/minutes keep their alignment (user-requested addition).
    /// </summary>
    public double ColonSlotWidth => HeroFontSize * ColonSlotWidthFactor;

    /// <summary>Gets the effective format actually used (custom when valid, otherwise the <see cref="ClockMode"/> preset).</summary>
    public string EffectiveFormat => _effectiveFormat;

    /// <summary>
    /// Gets a value indicating whether the current face needs a per-second refresh: a format with
    /// real second specifiers, or an analog face with a visible second hand.
    /// </summary>
    public bool RequiresPerSecond => _perSecond;

    /// <summary>Gets a value indicating whether a non-empty label is configured.</summary>
    public bool HasLabel => !string.IsNullOrWhiteSpace(Label);

    /// <inheritdoc />
    /// <remarks>
    /// Refreshes the mode/format live (base properties included), then recomputes the effective
    /// format, the displayed text, and the next boundary without a rebuild.
    /// </remarks>
    public override void ApplyConfig(WidgetConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        base.ApplyConfig(config);

        if (config is not ClockWidgetConfig clock)
        {
            return;
        }

        _mode = clock.Mode;
        _configuredFormat = clock.Format;
        _clockStyle = NormalizeStyle(clock.ClockStyle);
        _showSecondHand = clock.ShowSecondHand;
        _formatWarningLogged = false;
        RecomputeFormat();

        var blinkChanged = _blinkColon != clock.BlinkColon;
        var colonWasHidden = !_colonVisible;
        _blinkColon = clock.BlinkColon;
        _colonVisible = true;
        SyncBlinkTimer();

        try
        {
            UpdateText();
        }
        catch (Exception exception)
        {
            LogTickFailure(exception);
        }

        ScheduleNext();
        OnPropertyChanged(nameof(EffectiveFormat));
        OnPropertyChanged(nameof(RequiresPerSecond));
        OnPropertyChanged(nameof(HasLabel));
        OnPropertyChanged(nameof(HasColon));
        OnPropertyChanged(nameof(HeroFontSize));
        OnPropertyChanged(nameof(ColonDotDiameter));
        OnPropertyChanged(nameof(ColonDotGap));
        OnPropertyChanged(nameof(ColonSlotWidth));
        OnPropertyChanged(nameof(ClockStyle));
        OnPropertyChanged(nameof(IsAnalog));
        OnPropertyChanged(nameof(IsDigital));
        OnPropertyChanged(nameof(ShowSecondHand));
        OnPropertyChanged(nameof(HourAngle));
        OnPropertyChanged(nameof(MinuteAngle));
        OnPropertyChanged(nameof(SecondAngle));
        if (blinkChanged)
        {
            OnPropertyChanged(nameof(BlinkColon));
        }

        if (blinkChanged || colonWasHidden)
        {
            OnPropertyChanged(nameof(ColonVisible));
        }
    }

    /// <inheritdoc />
    protected override void OnDispose()
    {
        _disposed = true;
        _timer?.Dispose();
        _timer = null;
        StopBlinkTimer();

        if (_clockStateSource is { } source)
        {
            source.StateChanged -= OnClockStateChanged;
        }
    }

    private void OnClockStateChanged() => PostToUi(() =>
    {
        if (_disposed)
        {
            return;
        }

        // The system clock/time zone changed or the machine resumed: refresh the instant and the
        // next boundary rather than waiting for the stale timer.
        try
        {
            UpdateText();
        }
        catch (Exception exception)
        {
            LogTickFailure(exception);
        }

        ScheduleNext();
    });

    private void RecomputeFormat()
    {
        if (ClockFormat.TryCustomFormat(_configuredFormat, _culture))
        {
            _effectiveFormat = _configuredFormat!;
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(_configuredFormat) && !_formatWarningLogged)
            {
                _formatWarningLogged = true;
                _logger.Warning(
                    "Clock {WidgetId}: the custom format was invalid or over-length; using the {Mode} preset",
                    WidgetId,
                    _mode);
            }

            _effectiveFormat = ClockFormat.PresetFormat(_mode);
        }

        // The analog face with a visible second hand reuses the existing per-second boundary; no
        // additional timer is created. Without the second hand a minute boundary is enough.
        _perSecond = ClockFormat.RequiresPerSecondRefresh(_effectiveFormat)
            || (IsAnalog && _showSecondHand);
    }

    private bool UpdateText()
    {
        var now = Now();
        UpdateAngles(now);

        var text = now.ToString(_effectiveFormat, _culture);
        if (string.Equals(_displayText, text, StringComparison.Ordinal))
        {
            return false;
        }

        _displayText = text;
        OnPropertyChanged(nameof(DisplayText));
        OnPropertyChanged(nameof(HoursText));
        OnPropertyChanged(nameof(ColonText));
        OnPropertyChanged(nameof(MinutesText));
        OnPropertyChanged(nameof(HasColon));
        return true;
    }

    private void UpdateAngles(DateTimeOffset now)
    {
        var hour = now.Hour % 12;
        var minute = now.Minute;
        var second = now.Second;

        // Angles are degrees clockwise from 12 o'clock; the hour hand carries the minute/second
        // fraction and the minute hand carries the second fraction (user-requested formulas).
        SetAngle(ref _hourAngle, (hour + (minute / 60d) + (second / 3600d)) * 30d, nameof(HourAngle));
        SetAngle(ref _minuteAngle, (minute + (second / 60d)) * 6d, nameof(MinuteAngle));
        SetAngle(ref _secondAngle, _showSecondHand ? second * 6d : 0d, nameof(SecondAngle));
    }

    private void SetAngle(ref double field, double value, string propertyName)
    {
        if (field.Equals(value))
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }

    private static ClockStyle NormalizeStyle(ClockStyle style) =>
        style == ClockStyle.Analog ? ClockStyle.Analog : ClockStyle.Digital;

    private void SyncBlinkTimer()
    {
        if (_disposed || !_blinkColon || IsAnalog)
        {
            StopBlinkTimer();
            return;
        }

        if (_blinkTimer is not null)
        {
            return;
        }

        try
        {
            _blinkTimer = _timeProvider.CreateTimer(
                _ => PostToUi(ToggleColon),
                state: null,
                dueTime: TimeSpan.FromSeconds(1),
                period: TimeSpan.FromSeconds(1));
        }
        catch (Exception exception)
        {
            LogTickFailure(exception);
        }
    }

    private void StopBlinkTimer()
    {
        _blinkTimer?.Dispose();
        _blinkTimer = null;
    }

    private void ToggleColon()
    {
        if (_disposed || !_blinkColon)
        {
            return;
        }

        _colonVisible = !_colonVisible;
        OnPropertyChanged(nameof(ColonVisible));
    }

    private void ScheduleNext()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _timer?.Dispose();
            _timer = _timeProvider.CreateTimer(
                OnTimer,
                state: null,
                dueTime: ClockFormat.ComputeNextBoundary(Now(), _perSecond),
                period: Timeout.InfiniteTimeSpan);
        }
        catch (Exception exception)
        {
            LogTickFailure(exception);
        }
    }

    private void OnTimer(object? state) => PostToUi(() =>
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            UpdateText();
        }
        catch (Exception exception)
        {
            LogTickFailure(exception);
        }

        // Recompute the next boundary after every tick so the clock never drifts.
        ScheduleNext();
    });

    private DateTimeOffset Now() =>
        _timeZone is { } zone
            ? TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), zone)
            : _timeProvider.GetLocalNow();

    private void LogTickFailure(Exception exception)
    {
        if (_tickFailureLogged)
        {
            return;
        }

        _tickFailureLogged = true;
        _logger.Warning(
            exception,
            "Clock {WidgetId}: formatting or scheduling the tick failed; keeping the last valid text",
            WidgetId);
    }
}
