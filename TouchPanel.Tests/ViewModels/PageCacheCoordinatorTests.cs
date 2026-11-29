using TouchPanel.Config;
using TouchPanel.Monitoring;
using TouchPanel.Tests.Monitoring;
using TouchPanel.ViewModels;
using TouchPanel.ViewModels.Paging;
using TouchPanel.Widgets;

namespace TouchPanel.Tests.ViewModels;

/// <summary>
/// Composition-root page-cache seam (user-requested page caching): a normal-mode user switch reuses
/// the page instance (widget runtime state survives), while apply and edit-session/suspended page
/// builds clear the cache and produce a fresh page; replacing the running configuration (invalidate)
/// clears both the active and the inactive cached pages.
/// </summary>
public sealed class PageCacheCoordinatorTests
{
    [Fact]
    public void UserSwitch_ReusesTheCachedPageInstance()
    {
        var factory = new RecordingWidgetFactory();
        using var coordinator = CreateCoordinator(factory);
        var config = Config("first", "second");

        var first = coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out var firstCreated);
        var firstWidget = Assert.Single(first.Widgets);

        config.ActivePageId = "second";
        var second = coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out var secondCreated);

        config.ActivePageId = "first";
        var revisited = coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out var revisitedCreated);

        Assert.True(firstCreated);
        Assert.True(secondCreated);
        Assert.False(revisitedCreated);
        Assert.Same(first, revisited);

        config.ActivePageId = "second";
        Assert.Same(second, coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _));
        Assert.Equal(0, ((RecordingWidget)firstWidget).DisposeCount);
        Assert.Equal(2, coordinator.CachedPageCount);
        Assert.Equal(2, factory.Created.Count);
    }

    [Fact]
    public void Apply_ClearsTheCache_AndRebuildsTheActivePage()
    {
        var factory = new RecordingWidgetFactory();
        using var coordinator = CreateCoordinator(factory);
        var config = Config("first", "second");

        var first = coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _);
        var firstWidget = (RecordingWidget)Assert.Single(first.Widgets);

        config.ActivePageId = "second";
        coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _);
        Assert.Equal(2, coordinator.CachedPageCount);

        var rebuilt = coordinator.GetActivePage(config, PageCacheReason.Apply, out var created);

        Assert.True(created);
        Assert.NotSame(first, rebuilt);
        Assert.Equal(1, coordinator.CachedPageCount);
        Assert.Equal(1, firstWidget.DisposeCount);
    }

    [Fact]
    public void EditSession_ClearsTheCache_AndRebuildsTheActivePage()
    {
        var factory = new RecordingWidgetFactory();
        using var coordinator = CreateCoordinator(factory);
        var config = Config("first");

        var first = coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _);
        var firstWidget = (RecordingWidget)Assert.Single(first.Widgets);

        var rebuilt = coordinator.GetActivePage(config, PageCacheReason.EditSession, out var created);

        Assert.True(created);
        Assert.NotSame(first, rebuilt);
        Assert.Equal(1, firstWidget.DisposeCount);
        Assert.Equal(1, coordinator.CachedPageCount);
        Assert.Equal(2, factory.Created.Count);
    }

    [Fact]
    public void Invalidate_DisposesEveryCachedPage_AndIsIdempotent()
    {
        var factory = new RecordingWidgetFactory();
        using var coordinator = CreateCoordinator(factory);
        var config = Config("first", "second");

        coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _);
        config.ActivePageId = "second";
        coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _);

        Assert.Equal(2, coordinator.CachedPageCount);
        coordinator.Invalidate();
        coordinator.Invalidate();

        Assert.Equal(0, coordinator.CachedPageCount);
        Assert.All(factory.Created, widget => Assert.Equal(1, widget.DisposeCount));

        // The next user switch builds from scratch instead of resurrecting a disposed page.
        var next = coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out var created);
        Assert.True(created);
        Assert.Equal(3, factory.Created.Count);
        Assert.Equal(1, coordinator.CachedPageCount);
        Assert.Equal("second", next.PageId);
    }

    [Fact]
    public void Dispose_DisposesTheOwnedPages()
    {
        var factory = new RecordingWidgetFactory();
        var coordinator = CreateCoordinator(factory);
        var config = Config("first");

        coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _);
        coordinator.Dispose();
        coordinator.Dispose();

        Assert.All(factory.Created, widget => Assert.Equal(1, widget.DisposeCount));
    }

    [Theory]
    [InlineData(false, false, false, PageCacheReason.Apply)]
    [InlineData(false, true, false, PageCacheReason.Apply)]
    [InlineData(true, false, false, PageCacheReason.UserSwitch)]
    [InlineData(true, true, false, PageCacheReason.EditSession)]
    [InlineData(true, false, true, PageCacheReason.EditSession)]
    [InlineData(true, true, true, PageCacheReason.EditSession)]
    public void ResolveReason_SelectsReuseOnlyForANormalModeUserSwitch(
        bool animate,
        bool editModeActive,
        bool editSessionSuspended,
        PageCacheReason expected)
    {
        Assert.Equal(
            expected,
            PageCacheCoordinator.ResolveReason(animate, editModeActive, editSessionSuspended));
    }

    [Fact]
    public void InactiveCachedPage_KeepsItsTelemetrySubscription_UntilTheCacheClears()
    {
        // Documented trade-off: an inactive cached page keeps following the ~1 Hz source, so a gauge
        // updated while its page is off screen is current on return; clearing disposes it and drops
        // the subscription (no leak).
        var source = new FakeSnapshotSource();
        var registry = WidgetRegistry.CreateDefault(new WidgetCreationContext { SnapshotSource = source });
        using var coordinator = new PageCacheCoordinator(
            new PageViewModelCache(page => new PageViewModel(page, registry)));
        var config = new PanelConfig
        {
            SchemaVersion = PanelConfig.CurrentSchemaVersion,
            ActivePageId = "gauges",
            Pages =
            [
                new PageConfig
                {
                    Id = "gauges",
                    Widgets =
                    [
                        new GaugeWidgetConfig
                        {
                            Id = "cpu",
                            Width = 200,
                            Height = 100,
                            Sensor = SensorKeys.CpuTotal,
                            Minimum = 0,
                            Maximum = 100,
                        },
                    ],
                },
                new PageConfig { Id = "other", Widgets = [] },
            ],
        };

        var gaugePage = coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _);
        var gauge = Assert.IsType<GaugeWidgetViewModel>(Assert.Single(gaugePage.Widgets));

        config.ActivePageId = "other";
        coordinator.GetActivePage(config, PageCacheReason.UserSwitch, out _);

        source.Publish(new SensorSnapshot
        {
            CapturedAt = DateTimeOffset.UnixEpoch,
            CpuTotalPercent = 77,
        });

        Assert.True(gauge.IsAvailable);
        Assert.Equal(77d, gauge.Value);

        coordinator.Invalidate();

        source.Publish(new SensorSnapshot
        {
            CapturedAt = DateTimeOffset.UnixEpoch.AddSeconds(1),
            CpuTotalPercent = 42,
        });

        // Disposed with the cache: the last displayed value stays frozen and no longer follows.
        Assert.Equal(77d, gauge.Value);
    }

    private static PageCacheCoordinator CreateCoordinator(RecordingWidgetFactory factory) =>
        new(new PageViewModelCache(page => new PageViewModel(page, factory)));

    private static PanelConfig Config(params string[] pageIds) => new()
    {
        SchemaVersion = PanelConfig.CurrentSchemaVersion,
        ActivePageId = pageIds[0],
        Pages = [.. pageIds.Select(id => new PageConfig
        {
            Id = id,
            Widgets = [new LabelWidgetConfig { Id = $"widget-{id}", Label = id }],
        })],
    };

    private sealed class RecordingWidgetFactory : IWidgetViewModelFactory
    {
        public List<RecordingWidget> Created { get; } = [];

        public WidgetViewModelBase Create(WidgetConfig config)
        {
            var widget = new RecordingWidget(config);
            Created.Add(widget);
            return widget;
        }
    }

    private sealed class RecordingWidget : WidgetViewModelBase
    {
        public RecordingWidget(WidgetConfig config)
            : base(config, "Widget.Label")
        {
        }

        public int DisposeCount { get; private set; }

        protected override void OnDispose() => DisposeCount++;
    }
}
