using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TouchPanel.Config;
using TouchPanel.Tests.TestSupport;
using TouchPanel.ViewModels;
using TouchPanel.Views;
using TouchPanel.Widgets;

namespace TouchPanel.Tests.Views;

/// <summary>
/// Entrance-animation checks for the edit overlay (user-requested addition): the bottom edit sheet
/// slides up when edit mode turns on, and the property panel slides in from the right when a
/// widget's editor opens. The XAML is instantiated on an STA thread but never shown; the dispatcher
/// is pumped so the real animation clocks run, exactly like the existing menu-transition tests.
/// </summary>
public sealed class EditOverlayAnimationTests
{
    /// <summary>Generous upper bound for an entrance to settle (the animations are 200–220 ms).</summary>
    private const int EntranceTimeoutMilliseconds = 8000;

    [Fact]
    public async Task EnteringEditMode_AnimatesTheSheetUpAndSettlesAtRest()
    {
        using var sta = new StaThread();

        var state = await sta.InvokeAsync(() =>
        {
            var (overlay, host, service, _) = CreateOverlay();

            var sheet = Assert.IsType<StackPanel>(overlay.FindName("EditSheet"));
            var translate = Assert.IsType<TranslateTransform>(sheet.RenderTransform);
            var root = Assert.IsType<Grid>(overlay.FindName("OverlayRoot"));

            // Startup with edit mode off: the sheet is at rest and nothing is animating.
            var startup = (
                Animated: sheet.HasAnimatedProperties,
                Y: translate.Y,
                Opacity: sheet.Opacity,
                Visibility: sheet.Visibility);

            service.Enter(1024, 600);
            var immediately = (
                Animated: sheet.HasAnimatedProperties,
                Y: translate.Y,
                Opacity: sheet.Opacity);
            var startY = translate.Y;

            var samples = new List<(double Y, double Opacity)>();
            PumpUntil(
                host,
                () => !sheet.HasAnimatedProperties,
                () => samples.Add((translate.Y, sheet.Opacity)));

            host.UpdateLayout();
            return new
            {
                Startup = startup,
                Immediately = immediately,
                StartY = startY,
                Samples = samples,
                FinalY = translate.Y,
                FinalOpacity = sheet.Opacity,
                FinalAnimated = sheet.HasAnimatedProperties,
                FinalVisibility = root.Visibility,
                SheetHeight = sheet.ActualHeight,
            };
        });

        Assert.False(state.Startup.Animated, "Startup must not animate the sheet.");
        Assert.Equal(0, state.Startup.Y);
        Assert.Equal(1, state.Startup.Opacity);

        Assert.True(state.Immediately.Animated, "Entering edit mode must start the sheet entrance.");
        Assert.True(state.Immediately.Y > 0, $"The sheet must start below the bottom edge; started at Y={state.Immediately.Y}.");
        Assert.Equal(0, state.Immediately.Opacity);
        Assert.True(state.StartY > 0);
        Assert.True(state.SheetHeight > 0);

        // The sheet travels from its start offset back to zero while fading in.
        Assert.Contains(state.Samples, sample => sample.Y > 0.5 && sample.Y < state.StartY - 0.5);
        Assert.Contains(state.Samples, sample => sample.Opacity > 0 && sample.Opacity < 1);

        Assert.Equal(0, state.FinalY);
        Assert.Equal(1, state.FinalOpacity);
        Assert.False(state.FinalAnimated, "No animated transform/opacity may be left behind after the entrance.");
        Assert.Equal(Visibility.Visible, state.FinalVisibility);
    }

    [Fact]
    public async Task SelectingAWidget_AnimatesThePropertyPanelInFromTheRight()
    {
        using var sta = new StaThread();

        var state = await sta.InvokeAsync(() =>
        {
            var (overlay, host, service, page) = CreateOverlay();
            var panel = Assert.IsType<Border>(overlay.FindName("PropertyPanel"));
            var translate = Assert.IsType<TranslateTransform>(panel.RenderTransform);
            var flyoutHost = Assert.IsType<ContentControl>(overlay.FindName("PropertyFlyoutHost"));
            var sheet = Assert.IsType<StackPanel>(overlay.FindName("EditSheet"));

            service.Enter(1024, 600);
            PumpUntil(host, () => !sheet.HasAnimatedProperties);

            var collapsedBeforeSelection = panel.Visibility;

            service.SelectWidget(page.Widgets[0]);
            var collapsedAfterSelection = panel.Visibility;

            service.OpenPropertyEditor();
            var immediately = (
                Animated: panel.HasAnimatedProperties,
                X: translate.X,
                Opacity: panel.Opacity,
                Visibility: panel.Visibility,
                FlyoutVisibility: flyoutHost.Visibility,
                FlyoutHitTest: flyoutHost.IsHitTestVisible);
            var startX = translate.X;

            var samples = new List<(double X, double Opacity)>();
            PumpUntil(
                host,
                () => !panel.HasAnimatedProperties,
                () => samples.Add((translate.X, panel.Opacity)));

            host.UpdateLayout();
            return new
            {
                CollapsedBeforeSelection = collapsedBeforeSelection,
                CollapsedAfterSelection = collapsedAfterSelection,
                Immediately = immediately,
                StartX = startX,
                PanelWidth = panel.Width,
                Samples = samples,
                FinalX = translate.X,
                FinalOpacity = panel.Opacity,
                FinalAnimated = panel.HasAnimatedProperties,
                FinalVisibility = panel.Visibility,
                FlyoutVisibility = flyoutHost.Visibility,
                FlyoutHitTest = flyoutHost.IsHitTestVisible,
            };
        });

        Assert.Equal(Visibility.Collapsed, state.CollapsedBeforeSelection);
        Assert.Equal(Visibility.Collapsed, state.CollapsedAfterSelection);
        Assert.True(state.Immediately.Animated, "Opening the editor must start the panel entrance.");
        Assert.True(
            state.Immediately.X >= state.PanelWidth - 0.5,
            $"The panel must start at least its own width to the right; was {state.Immediately.X} for a {state.PanelWidth} panel.");
        Assert.Equal(0, state.Immediately.Opacity);
        Assert.Equal(Visibility.Visible, state.Immediately.Visibility);

        // The flyout stays hidden while the panel moves; the transform cannot reach it (sibling).
        Assert.Equal(Visibility.Collapsed, state.Immediately.FlyoutVisibility);
        Assert.False(state.Immediately.FlyoutHitTest);

        Assert.Contains(state.Samples, sample => sample.X > 0.5 && sample.X < state.StartX - 0.5);
        Assert.Contains(state.Samples, sample => sample.Opacity > 0 && sample.Opacity < 1);

        Assert.Equal(0, state.FinalX);
        Assert.Equal(1, state.FinalOpacity);
        Assert.False(state.FinalAnimated, "No animated transform/opacity may be left behind after the entrance.");
        Assert.Equal(Visibility.Visible, state.FinalVisibility);
        Assert.Equal(Visibility.Visible, state.FlyoutVisibility);
        Assert.True(state.FlyoutHitTest);
    }

    [Fact]
    public async Task ReopeningForAnotherSelection_DoesNotReplayThePanelEntrance()
    {
        using var sta = new StaThread();

        var state = await sta.InvokeAsync(() =>
        {
            var (overlay, host, service, page) = CreateOverlay();
            var panel = Assert.IsType<Border>(overlay.FindName("PropertyPanel"));
            var translate = Assert.IsType<TranslateTransform>(panel.RenderTransform);

            service.Enter(1024, 600);
            service.SelectWidget(page.Widgets[0]);
            service.OpenPropertyEditor();
            PumpUntil(host, () => !panel.HasAnimatedProperties);

            // Re-opening the same editor (same selection) is a no-op and stays put.
            var beforeReopen = (Animated: panel.HasAnimatedProperties, X: translate.X, Opacity: panel.Opacity);
            service.OpenPropertyEditor();
            var afterReopen = (Animated: panel.HasAnimatedProperties, X: translate.X, Opacity: panel.Opacity);

            // Switching the selection while the editor is open closes it and then opens the editor of
            // the new widget: that continuation must appear settled, not replay the slide.
            service.SelectWidget(page.Widgets[1]);
            var afterSwitch = (
                Animated: panel.HasAnimatedProperties,
                X: translate.X,
                Opacity: panel.Opacity,
                Visibility: panel.Visibility);

            service.OpenPropertyEditor();
            var reopened = (
                Animated: panel.HasAnimatedProperties,
                X: translate.X,
                Opacity: panel.Opacity,
                Visibility: panel.Visibility);

            return new
            {
                BeforeReopen = beforeReopen,
                AfterReopen = afterReopen,
                AfterSwitch = afterSwitch,
                Reopened = reopened,
            };
        });

        Assert.False(state.BeforeReopen.Animated);
        Assert.Equal(0, state.BeforeReopen.X);

        Assert.False(state.AfterReopen.Animated, "Re-opening the same editor must not animate.");
        Assert.Equal(0, state.AfterReopen.X);
        Assert.Equal(1, state.AfterReopen.Opacity);

        Assert.False(state.AfterSwitch.Animated);
        Assert.Equal(Visibility.Collapsed, state.AfterSwitch.Visibility);

        Assert.False(state.Reopened.Animated, "Switching selection must not replay the panel entrance.");
        Assert.Equal(0, state.Reopened.X);
        Assert.Equal(1, state.Reopened.Opacity);
        Assert.Equal(Visibility.Visible, state.Reopened.Visibility);
    }

    [Fact]
    public async Task Deselecting_HidesThePanelInstantlyWithoutResidue()
    {
        using var sta = new StaThread();

        var state = await sta.InvokeAsync(() =>
        {
            var (overlay, host, service, page) = CreateOverlay();
            var panel = Assert.IsType<Border>(overlay.FindName("PropertyPanel"));
            var translate = Assert.IsType<TranslateTransform>(panel.RenderTransform);
            var flyoutHost = Assert.IsType<ContentControl>(overlay.FindName("PropertyFlyoutHost"));

            service.Enter(1024, 600);
            service.SelectWidget(page.Widgets[0]);
            service.OpenPropertyEditor();
            PumpUntil(host, () => !panel.HasAnimatedProperties);

            service.SelectWidget(null);
            overlay.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);

            return (
                Visibility: panel.Visibility,
                Animated: panel.HasAnimatedProperties,
                X: translate.X,
                Opacity: panel.Opacity,
                FlyoutVisibility: flyoutHost.Visibility);
        });

        // Exit is instant because the panel's Visibility is bound to HasPropertyEditor (existing
        // behaviour kept); the documented state is the normal resting state.
        Assert.Equal(Visibility.Collapsed, state.Visibility);
        Assert.False(state.Animated);
        Assert.Equal(0, state.X);
        Assert.Equal(1, state.Opacity);
        Assert.Equal(Visibility.Visible, state.FlyoutVisibility);
    }

    [Fact]
    public async Task RapidEnterExitAndSelectionChanges_ConvergeWithoutResidualAnimations()
    {
        using var sta = new StaThread();

        var state = await sta.InvokeAsync(() =>
        {
            var (overlay, host, service, page) = CreateOverlay();
            var root = Assert.IsType<Grid>(overlay.FindName("OverlayRoot"));
            var sheet = Assert.IsType<StackPanel>(overlay.FindName("EditSheet"));
            var sheetTranslate = Assert.IsType<TranslateTransform>(sheet.RenderTransform);
            var panel = Assert.IsType<Border>(overlay.FindName("PropertyPanel"));
            var panelTranslate = Assert.IsType<TranslateTransform>(panel.RenderTransform);

            // Enter and exit immediately: the entrance is cancelled, not left mid-flight.
            service.Enter(1024, 600);
            var sheetWasAnimating = sheet.HasAnimatedProperties;
            service.ExitAsync().GetAwaiter().GetResult();
            overlay.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            var afterRapidExit = (
                Animated: sheet.HasAnimatedProperties,
                Y: sheetTranslate.Y,
                Opacity: sheet.Opacity,
                Visibility: root.Visibility);

            // Re-enter and exit mid-flight again, then re-enter and let it settle.
            service.Enter(1024, 600);
            service.ExitAsync().GetAwaiter().GetResult();
            service.Enter(1024, 600);
            PumpUntil(host, () => !sheet.HasAnimatedProperties);
            var afterReenter = (
                Animated: sheet.HasAnimatedProperties,
                Y: sheetTranslate.Y,
                Opacity: sheet.Opacity,
                Visibility: root.Visibility);

            // Open the editor and immediately switch selection; the panel must converge settled.
            service.SelectWidget(page.Widgets[0]);
            service.OpenPropertyEditor();
            var panelWasAnimating = panel.HasAnimatedProperties;
            service.SelectWidget(page.Widgets[1]);
            service.OpenPropertyEditor();
            var afterRapidSwitch = (
                Animated: panel.HasAnimatedProperties,
                X: panelTranslate.X,
                Opacity: panel.Opacity,
                Visibility: panel.Visibility);

            // Deselect and open again: a genuine entrance may run, and it settles at rest.
            service.SelectWidget(null);
            service.SelectWidget(page.Widgets[0]);
            service.OpenPropertyEditor();
            PumpUntil(host, () => !panel.HasAnimatedProperties);
            var afterFreshOpen = (
                Animated: panel.HasAnimatedProperties,
                X: panelTranslate.X,
                Opacity: panel.Opacity,
                Visibility: panel.Visibility);

            return new
            {
                SheetWasAnimating = sheetWasAnimating,
                AfterRapidExit = afterRapidExit,
                AfterReenter = afterReenter,
                PanelWasAnimating = panelWasAnimating,
                AfterRapidSwitch = afterRapidSwitch,
                AfterFreshOpen = afterFreshOpen,
            };
        });

        Assert.True(state.SheetWasAnimating, "The first entry must have started an entrance to cancel.");
        Assert.False(state.AfterRapidExit.Animated, "A rapid exit must not leave the sheet animating.");
        Assert.Equal(0, state.AfterRapidExit.Y);
        Assert.Equal(1, state.AfterRapidExit.Opacity);
        Assert.Equal(Visibility.Collapsed, state.AfterRapidExit.Visibility);

        Assert.False(state.AfterReenter.Animated);
        Assert.Equal(0, state.AfterReenter.Y);
        Assert.Equal(1, state.AfterReenter.Opacity);
        Assert.Equal(Visibility.Visible, state.AfterReenter.Visibility);

        Assert.True(state.PanelWasAnimating, "The first editor open must have started an entrance to cancel.");
        Assert.False(state.AfterRapidSwitch.Animated, "A rapid selection switch must converge to the settled panel.");
        Assert.Equal(0, state.AfterRapidSwitch.X);
        Assert.Equal(1, state.AfterRapidSwitch.Opacity);
        Assert.Equal(Visibility.Visible, state.AfterRapidSwitch.Visibility);

        Assert.False(state.AfterFreshOpen.Animated);
        Assert.Equal(0, state.AfterFreshOpen.X);
        Assert.Equal(1, state.AfterFreshOpen.Opacity);
        Assert.Equal(Visibility.Visible, state.AfterFreshOpen.Visibility);
    }

    [Fact]
    public async Task DataContextReplacement_DetachesHandlersAndDoesNotAnimate()
    {
        using var sta = new StaThread();

        var state = await sta.InvokeAsync(() =>
        {
            var config = ConfigWithTwoWidgets();
            var registry = WidgetRegistry.CreateDefault();
            var page = PageViewModel.CreateForActivePage(config, registry);
            var first = new EditModeService(config, page, new RecordingConfigStore(), factory: registry, palette: registry);

            var overlay = new EditOverlay();
            var host = new Grid { Width = 1024, Height = 600 };
            host.Children.Add(overlay);
            overlay.DataContext = first;
            overlay.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            host.Measure(new Size(1024, 600));
            host.Arrange(new Rect(0, 0, 1024, 600));
            host.UpdateLayout();

            var sheet = Assert.IsType<StackPanel>(overlay.FindName("EditSheet"));
            var sheetTranslate = Assert.IsType<TranslateTransform>(sheet.RenderTransform);
            var root = Assert.IsType<Grid>(overlay.FindName("OverlayRoot"));
            var panel = Assert.IsType<Border>(overlay.FindName("PropertyPanel"));
            var panelTranslate = Assert.IsType<TranslateTransform>(panel.RenderTransform);

            first.Enter(1024, 600);
            first.SelectWidget(page.Widgets[0]);
            first.OpenPropertyEditor();
            var animatingBeforeSwap = (Sheet: sheet.HasAnimatedProperties, Panel: panel.HasAnimatedProperties);

            // Page rebuild: a fresh service is attached while the overlay is still animating. The
            // replacement must be applied instantly and the old service detached.
            var replacement = new EditModeService(config, page, new RecordingConfigStore(), factory: registry, palette: registry);
            overlay.DataContext = replacement;
            overlay.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            var afterSwap = (
                SheetAnimated: sheet.HasAnimatedProperties,
                SheetY: sheetTranslate.Y,
                SheetOpacity: sheet.Opacity,
                PanelAnimated: panel.HasAnimatedProperties,
                PanelX: panelTranslate.X,
                PanelOpacity: panel.Opacity);

            // The stale instance must not drive this overlay any more.
            first.ExitAsync().GetAwaiter().GetResult();
            first.Enter(1024, 600);
            overlay.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            var afterStaleEnter = (Animated: sheet.HasAnimatedProperties, Y: sheetTranslate.Y);

            // The live instance still animates exactly once on its real entry.
            replacement.Enter(1024, 600);
            var liveEnterAnimated = sheet.HasAnimatedProperties;
            PumpUntil(host, () => !sheet.HasAnimatedProperties);
            var afterLiveEnter = (
                Animated: sheet.HasAnimatedProperties,
                Y: sheetTranslate.Y,
                Opacity: sheet.Opacity,
                Visibility: root.Visibility);

            return new
            {
                AnimatingBeforeSwap = animatingBeforeSwap,
                AfterSwap = afterSwap,
                AfterStaleEnter = afterStaleEnter,
                LiveEnterAnimated = liveEnterAnimated,
                AfterLiveEnter = afterLiveEnter,
            };
        });

        Assert.True(state.AnimatingBeforeSwap.Sheet);
        Assert.True(state.AnimatingBeforeSwap.Panel);

        Assert.False(state.AfterSwap.SheetAnimated, "A data-context replacement must not animate the sheet.");
        Assert.Equal(0, state.AfterSwap.SheetY);
        Assert.Equal(1, state.AfterSwap.SheetOpacity);
        Assert.False(state.AfterSwap.PanelAnimated, "A data-context replacement must not leave the panel animating.");
        Assert.Equal(0, state.AfterSwap.PanelX);
        Assert.Equal(1, state.AfterSwap.PanelOpacity);

        Assert.False(state.AfterStaleEnter.Animated, "The replaced service handler must be detached.");
        Assert.Equal(0, state.AfterStaleEnter.Y);

        Assert.True(state.LiveEnterAnimated, "The live service must still play the entrance once.");
        Assert.False(state.AfterLiveEnter.Animated);
        Assert.Equal(0, state.AfterLiveEnter.Y);
        Assert.Equal(1, state.AfterLiveEnter.Opacity);
        Assert.Equal(Visibility.Visible, state.AfterLiveEnter.Visibility);
    }

    private static (EditOverlay Overlay, Grid Host, EditModeService Service, PageViewModel Page) CreateOverlay()
    {
        var config = ConfigWithTwoWidgets();
        var registry = WidgetRegistry.CreateDefault();
        var page = PageViewModel.CreateForActivePage(config, registry);
        var service = new EditModeService(config, page, new RecordingConfigStore(), factory: registry, palette: registry);

        var overlay = new EditOverlay();
        var host = new Grid { Width = 1024, Height = 600 };
        host.Children.Add(overlay);
        overlay.DataContext = service;
        overlay.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        host.Measure(new Size(1024, 600));
        host.Arrange(new Rect(0, 0, 1024, 600));
        host.UpdateLayout();

        return (overlay, host, service, page);
    }

    /// <summary>
    /// Pumps the real dispatcher (layout plus animation clocks) until <paramref name="isSettled"/>
    /// returns true. The optional sampler records the live animated values on every tick; the guard
    /// timer only prevents a hang and is never used as a timing assertion.
    /// </summary>
    private static void PumpUntil(Grid host, Func<bool> isSettled, Action? sample = null)
    {
        var frame = new DispatcherFrame();
        var poll = new DispatcherTimer(
            TimeSpan.FromMilliseconds(10),
            DispatcherPriority.Render,
            (_, _) =>
            {
                host.UpdateLayout();
                sample?.Invoke();
                if (isSettled())
                {
                    frame.Continue = false;
                }
            },
            Dispatcher.CurrentDispatcher);
        var guard = new DispatcherTimer(
            TimeSpan.FromMilliseconds(EntranceTimeoutMilliseconds),
            DispatcherPriority.Background,
            (_, _) => frame.Continue = false,
            Dispatcher.CurrentDispatcher);

        poll.Start();
        guard.Start();
        Dispatcher.PushFrame(frame);
        poll.Stop();
        guard.Stop();
    }

    private static PanelConfig ConfigWithTwoWidgets() => new()
    {
        SchemaVersion = PanelConfig.CurrentSchemaVersion,
        ActivePageId = "main",
        Pages =
        [
            new PageConfig
            {
                Id = "main",
                Widgets =
                [
                    new LabelWidgetConfig { Id = "l1", X = 0, Y = 0, Width = 200, Height = 40, Label = "One" },
                    new LabelWidgetConfig { Id = "l2", X = 0, Y = 50, Width = 200, Height = 40, Label = "Two" },
                ],
            },
        ],
    };
}
