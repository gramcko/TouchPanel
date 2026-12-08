using System.Globalization;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels;

namespace TouchPanel.Tests.ViewModels;

/// <summary>
/// Clock widget view model (RF-046/M3-RF-462/463): preset/custom format resolution with a safe
/// fallback and a logged warning, culture pinning, escaped-literal-aware cadence (minute vs
/// per-second), boundary recomputation on ticks and on injected OS clock-state events, and
/// update-on-change-only behavior — all deterministic through an injected <see cref="TimeProvider"/>.
/// </summary>
public sealed class ClockWidgetTests
{
    private static readonly DateTimeOffset Noon = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void PresetTime24_ShowsTheTimeAndRefreshesOnTheMinuteBoundary()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);

        Assert.Equal("12:00", vm.DisplayText);
        Assert.False(vm.RequiresPerSecond);

        clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal("12:00", vm.DisplayText);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("12:01", vm.DisplayText);
    }

    [Theory]
    [InlineData(12, 0, 0, 0d, 0d, 0d)]
    [InlineData(3, 0, 0, 90d, 0d, 0d)]
    [InlineData(6, 45, 0, 202.5, 270d, 0d)]
    [InlineData(11, 59, 59, 359.9916666666667, 359.9, 354d)]
    public void AnalogAngles_UseClockwiseFromTwelveWithMinuteAndSecondFractions(
        int hour,
        int minute,
        int second,
        double expectedHour,
        double expectedMinute,
        double expectedSecond)
    {
        var clock = new FakeTimeProvider
        {
            UtcNow = new DateTimeOffset(2026, 1, 1, hour, minute, second, TimeSpan.Zero),
        };
        using var vm = Create(
            new ClockWidgetConfig { Id = "c", ClockStyle = ClockStyle.Analog },
            clock);

        Assert.True(vm.IsAnalog);
        Assert.False(vm.IsDigital);
        Assert.Equal(expectedHour, vm.HourAngle, precision: 9);
        Assert.Equal(expectedMinute, vm.MinuteAngle, precision: 9);
        Assert.Equal(expectedSecond, vm.SecondAngle, precision: 9);
    }

    [Fact]
    public void AnalogAngles_RefreshOnTheExistingPerSecondTick()
    {
        var clock = new FakeTimeProvider { UtcNow = new DateTimeOffset(2026, 1, 1, 3, 0, 0, TimeSpan.Zero) };
        using var vm = Create(
            new ClockWidgetConfig { Id = "c", ClockStyle = ClockStyle.Analog },
            clock);

        Assert.True(vm.RequiresPerSecond);
        Assert.Equal(0d, vm.SecondAngle);

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(6d, vm.SecondAngle, precision: 9);
        Assert.Equal(90.0083333333333, vm.HourAngle, precision: 9);
        Assert.Equal(0.1, vm.MinuteAngle, precision: 9);
    }

    [Fact]
    public void AnalogSecondHandHidden_ForcesAZeroAngleAndMinuteCadence()
    {
        var clock = new FakeTimeProvider { UtcNow = new DateTimeOffset(2026, 1, 1, 3, 0, 30, TimeSpan.Zero) };
        using var vm = Create(
            new ClockWidgetConfig { Id = "c", ClockStyle = ClockStyle.Analog, ShowSecondHand = false },
            clock);

        Assert.False(vm.ShowSecondHand);
        Assert.Equal(0d, vm.SecondAngle);
        Assert.False(vm.RequiresPerSecond);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(0d, vm.SecondAngle);
    }

    [Fact]
    public void ApplyConfig_SwitchesStyleAndSecondHandImmediately()
    {
        var clock = new FakeTimeProvider { UtcNow = new DateTimeOffset(2026, 1, 1, 6, 45, 30, TimeSpan.Zero) };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);

        Assert.True(vm.IsDigital);
        Assert.Equal("06:45", vm.DisplayText);

        var changed = new List<string?>();
        vm.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", ClockStyle = ClockStyle.Analog });

        Assert.True(vm.IsAnalog);
        Assert.False(vm.IsDigital);
        Assert.Equal(202.75, vm.HourAngle, precision: 9);
        Assert.Equal(273d, vm.MinuteAngle, precision: 9);
        Assert.Equal(180d, vm.SecondAngle, precision: 9);
        Assert.True(vm.RequiresPerSecond);
        Assert.Contains(nameof(ClockWidgetViewModel.IsAnalog), changed);
        Assert.Contains(nameof(ClockWidgetViewModel.HourAngle), changed);

        // The digital readout stays intact even while the analog face is active.
        Assert.Equal("06:45", vm.DisplayText);

        vm.ApplyConfig(new ClockWidgetConfig
        {
            Id = "c",
            ClockStyle = ClockStyle.Analog,
            ShowSecondHand = false,
        });

        Assert.False(vm.ShowSecondHand);
        Assert.Equal(0d, vm.SecondAngle);
        Assert.False(vm.RequiresPerSecond);

        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", ClockStyle = ClockStyle.Digital });
        Assert.True(vm.IsDigital);
    }

    [Fact]
    public void Time12Preset_AmPmDesignatorDoesNotForcePerSecond()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time12 }, clock);

        Assert.Equal("12:00 PM", vm.DisplayText);
        Assert.False(vm.RequiresPerSecond);

        clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal("12:00 PM", vm.DisplayText);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("12:01 PM", vm.DisplayText);
    }

    [Fact]
    public void CustomSecondsFormat_RefreshesEverySecond()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(
            new ClockWidgetConfig { Id = "c", Format = "HH:mm:ss" },
            clock);

        Assert.Equal("12:00:00", vm.DisplayText);
        Assert.True(vm.RequiresPerSecond);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("12:00:01", vm.DisplayText);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("12:00:02", vm.DisplayText);
    }

    [Fact]
    public void InvalidCustomFormat_IsIgnoredWithAWarningAndThePresetIsUsed()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        var (logger, sink) = TestLoggerFactory.Create();

        using var vm = Create(
            new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24, Format = "%" },
            clock,
            logger: logger);

        Assert.Equal("HH:mm", vm.EffectiveFormat);
        Assert.Equal("12:00", vm.DisplayText);
        Assert.Single(sink.Events);
    }

    [Fact]
    public void OverLengthCustomFormat_IsIgnoredWithAWarningAndThePresetIsUsed()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        var (logger, sink) = TestLoggerFactory.Create();

        using var vm = Create(
            new ClockWidgetConfig { Id = "c", Format = new string('H', ClockWidgetConfig.MaxFormatLength + 1) },
            clock,
            logger: logger);

        Assert.Equal("HH:mm", vm.EffectiveFormat);
        Assert.Single(sink.Events);
    }

    [Fact]
    public void QuotedLiteralSeconds_DoNotForcePerSecond()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Format = "HH:mm 'seconds'" }, clock);

        Assert.False(vm.RequiresPerSecond);
        Assert.Equal("12:00 seconds", vm.DisplayText);

        clock.Advance(TimeSpan.FromSeconds(59));
        Assert.Equal("12:00 seconds", vm.DisplayText);
    }

    [Fact]
    public void DisplayCulture_IsPinnedAtConstruction()
    {
        var clock = new FakeTimeProvider { UtcNow = new DateTimeOffset(2026, 1, 15, 8, 0, 0, TimeSpan.Zero) };
        var culture = CultureInfo.GetCultureInfo("de-DE");

        using var vm = Create(new ClockWidgetConfig { Id = "c", Format = "MMMM" }, clock, culture: culture);

        Assert.Equal("Januar", vm.DisplayText);
    }

    [Fact]
    public void ClockStateEvent_RecomputesTheNextBoundaryAndTheText()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        var state = new FakeClockStateSource();
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock, state);

        Assert.Equal("12:00", vm.DisplayText);

        // The wall clock jumped (time-zone change / resume) while the timer was mid-boundary.
        clock.UtcNow = Noon.AddMinutes(5);
        state.Raise();

        Assert.Equal("12:05", vm.DisplayText);
        Assert.Equal(1, state.RaiseCount);
        Assert.True(clock.HasScheduledTimer);
    }

    [Fact]
    public void UnchangedText_RaisesNoDisplayTextNotification()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        // Two sub-boundary advances do not change the displayed minute.
        clock.Advance(TimeSpan.FromSeconds(20));
        clock.Advance(TimeSpan.FromSeconds(20));

        Assert.DoesNotContain(nameof(ClockWidgetViewModel.DisplayText), changed);
    }

    [Fact]
    public void ApplyConfig_RefreshesModeFormatAndTextWithoutARebuild()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);

        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time12 });

        Assert.Equal("h:mm tt", vm.EffectiveFormat);
        Assert.Equal("12:00 PM", vm.DisplayText);
        Assert.False(vm.RequiresPerSecond);
    }

    [Fact]
    public void TimerCreationFailure_DegradesToTheInitialTextWithoutThrowing()
    {
        using var vm = new ClockWidgetViewModel(
            new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 },
            clockStateSource: null,
            timeProvider: new ThrowingTimeProvider(),
            culture: CultureInfo.InvariantCulture,
            timeZone: TimeZoneInfo.Utc);

        Assert.Equal("12:00", vm.DisplayText);
        Assert.False(string.IsNullOrEmpty(vm.EffectiveFormat));
    }

    [Fact]
    public void DisplayTextSplitsIntoHoursColonAndMinutes()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);

        Assert.Equal("12", vm.HoursText);
        Assert.Equal(":", vm.ColonText);
        Assert.Equal("00", vm.MinutesText);
        Assert.Equal(vm.DisplayText, vm.HoursText + vm.ColonText + vm.MinutesText);

        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time12 });
        Assert.Equal("00 PM", vm.MinutesText);
        Assert.Equal(vm.DisplayText, vm.HoursText + vm.ColonText + vm.MinutesText);

        // A colon-free format (date) renders as one run: hours carries the text, colon/minutes empty.
        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", Mode = ClockMode.DateLong });
        Assert.Equal(string.Empty, vm.ColonText);
        Assert.Equal(string.Empty, vm.MinutesText);
        Assert.Equal(vm.DisplayText, vm.HoursText);
    }

    [Fact]
    public void ColonDots_DefaultToTheMeasuredDigitDotSizeAt34DipAndScaleWithFontSize()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);

        Assert.Equal(34, vm.HeroFontSize);
        Assert.Equal(34 * 0.072, vm.ColonDotDiameter, precision: 6);
        Assert.Equal(34 * 0.33, vm.ColonDotGap, precision: 6);
        Assert.Equal(34 * 0.62, vm.ColonSlotWidth, precision: 6);
        Assert.True(vm.HasColon);

        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24, FontSize = 60 });

        Assert.Equal(60, vm.HeroFontSize);
        Assert.Equal(60 * 0.072, vm.ColonDotDiameter, precision: 6);
        Assert.Equal(60 * 0.33, vm.ColonDotGap, precision: 6);
        Assert.Equal(60 * 0.62, vm.ColonSlotWidth, precision: 6);

        // Date-only formats have no colon, so the visual dots collapse.
        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", Mode = ClockMode.DateLong, FontSize = 60 });
        Assert.False(vm.HasColon);
    }

    [Fact]
    public void BlinkColon_DefaultsToTrueAndTogglesTheColonOncePerSecond()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);

        Assert.True(vm.BlinkColon);
        Assert.True(vm.ColonVisible);
        Assert.Equal(2, clock.ActiveTimerCount); // boundary timer + blink timer

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(vm.ColonVisible);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(vm.ColonVisible);
    }

    [Fact]
    public void BlinkDisabled_DoesNotCreateABlinkTimerAndTheColonStaysVisible()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(
            new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24, BlinkColon = false },
            clock);

        Assert.False(vm.BlinkColon);
        Assert.Equal(1, clock.ActiveTimerCount); // only the boundary timer

        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.True(vm.ColonVisible);
    }

    [Fact]
    public void ApplyConfig_StartsAndStopsTheBlinkTimerLive()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        using var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);
        Assert.Equal(2, clock.ActiveTimerCount);

        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24, BlinkColon = false });
        Assert.False(vm.BlinkColon);
        Assert.Equal(1, clock.ActiveTimerCount);

        vm.ApplyConfig(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24, BlinkColon = true });
        Assert.True(vm.BlinkColon);
        Assert.Equal(2, clock.ActiveTimerCount);
    }

    [Fact]
    public void Dispose_StopsTheBlinkTimer()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        var vm = Create(new ClockWidgetConfig { Id = "c", Mode = ClockMode.Time24 }, clock);
        Assert.Equal(2, clock.ActiveTimerCount);

        vm.Dispose();

        Assert.Equal(0, clock.ActiveTimerCount);
        clock.Advance(TimeSpan.FromSeconds(3));
        Assert.True(vm.ColonVisible);
    }

    [Fact]
    public void Dispose_UnsubscribesFromTheClockStateSource()
    {
        var clock = new FakeTimeProvider { UtcNow = Noon };
        var state = new FakeClockStateSource();
        var vm = Create(new ClockWidgetConfig { Id = "c" }, clock, state);

        vm.Dispose();

        clock.UtcNow = Noon.AddHours(1);
        state.Raise();

        Assert.Equal("12:00", vm.DisplayText);
    }

    private static ClockWidgetViewModel Create(
        ClockWidgetConfig config,
        FakeTimeProvider clock,
        FakeClockStateSource? state = null,
        Serilog.ILogger? logger = null,
        CultureInfo? culture = null) =>
        new(
            config,
            state,
            clock,
            dispatch: null,
            logger,
            culture: culture ?? CultureInfo.InvariantCulture,
            timeZone: TimeZoneInfo.Utc);

    private sealed class ThrowingTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Noon;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            throw new InvalidOperationException("timers unavailable");
    }
}
