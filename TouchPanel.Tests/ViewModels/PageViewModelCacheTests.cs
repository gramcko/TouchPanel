using TouchPanel.Config;
using TouchPanel.ViewModels.Paging;

namespace TouchPanel.Tests.ViewModels;

/// <summary>
/// Page-cache policy (user-requested page caching): repeated requests return one instance, the
/// bounded LRU keeps the active page and evicts the least-recently-used inactive one (including
/// capacity one), clear/dispose release exactly the owned pages and are idempotent, and a factory
/// failure propagates without caching a null or evicting anything.
/// </summary>
public sealed class PageViewModelCacheTests
{
    [Fact]
    public void RepeatedGetOrCreate_ReturnsTheSameInstance_AndBuildsOnce()
    {
        var built = new List<string>();
        using var cache = new PageViewModelCache(page =>
        {
            built.Add(page.Id);
            return new FakePage(page.Id);
        });
        var page = Page("main");

        var first = cache.GetOrCreate(page, out var firstCreated);
        var second = cache.GetOrCreate(page, out var secondCreated);

        Assert.Same(first, second);
        Assert.True(firstCreated);
        Assert.False(secondCreated);
        Assert.Equal(["main"], built);
        Assert.Equal(1, cache.Count);
        Assert.Equal("main", cache.ActivePageId);
        Assert.True(cache.Contains("main"));
        Assert.True(cache.TryGet("main", out var cached));
        Assert.Same(first, cached);
    }

    [Fact]
    public void Lru_EvictsTheLeastRecentlyUsedInactivePage()
    {
        var pages = new Dictionary<string, FakePage>(StringComparer.Ordinal);
        using var cache = new PageViewModelCache(
            page =>
            {
                var fake = new FakePage(page.Id);
                pages.Add(page.Id, fake);
                return fake;
            },
            capacity: 3);

        cache.GetOrCreate(Page("a"));
        cache.GetOrCreate(Page("b"));
        cache.GetOrCreate(Page("c"));

        // Touch "a" so "b" becomes the least-recently-used inactive entry.
        cache.GetOrCreate(Page("a"));
        cache.GetOrCreate(Page("d"));

        Assert.False(cache.Contains("b"));
        Assert.Equal(1, pages["b"].DisposeCount);
        Assert.True(cache.Contains("a"));
        Assert.True(cache.Contains("c"));
        Assert.True(cache.Contains("d"));
        Assert.Equal(3, cache.Count);

        // "d" is active, so the next insertion evicts "c" (now the LRU inactive entry).
        cache.GetOrCreate(Page("e"));

        Assert.False(cache.Contains("c"));
        Assert.Equal(1, pages["c"].DisposeCount);
        Assert.True(cache.Contains("a"));
        Assert.True(cache.Contains("d"));
        Assert.True(cache.Contains("e"));
    }

    [Fact]
    public void ActivePage_IsNeverEvicted()
    {
        var pages = new Dictionary<string, FakePage>(StringComparer.Ordinal);
        using var cache = new PageViewModelCache(
            page =>
            {
                var fake = new FakePage(page.Id);
                pages.Add(page.Id, fake);
                return fake;
            },
            capacity: 2);

        var a = cache.GetOrCreate(Page("a"));
        cache.GetOrCreate(Page("b"));

        // Touch "a": it becomes active and "b" the LRU inactive entry.
        Assert.Same(a, cache.GetOrCreate(Page("a")));
        cache.GetOrCreate(Page("c"));

        Assert.True(cache.Contains("a"));
        Assert.True(cache.Contains("c"));
        Assert.True(cache.TryGet("c", out var c));
        Assert.NotNull(c);
        Assert.Equal("c", cache.ActivePageId);

        Assert.Same(a, cache.GetOrCreate(Page("a")));
        Assert.Equal(0, pages["a"].DisposeCount);
        Assert.Equal("a", cache.ActivePageId);
    }

    [Fact]
    public void CapacityOne_KeepsTheNewlyActivePage_AndDisposesTheFormerOne()
    {
        var pages = new Dictionary<string, FakePage>(StringComparer.Ordinal);
        using var cache = new PageViewModelCache(
            page =>
            {
                var fake = new FakePage(page.Id);
                pages.Add(page.Id, fake);
                return fake;
            },
            capacity: 1);

        cache.GetOrCreate(Page("a"));
        var b = cache.GetOrCreate(Page("b"));

        Assert.Equal(1, cache.Count);
        Assert.Equal("b", cache.ActivePageId);
        Assert.False(cache.Contains("a"));
        Assert.True(cache.Contains("b"));
        Assert.Same(b, cache.GetOrCreate(Page("b")));
        Assert.Equal(1, pages["a"].DisposeCount);
        Assert.Equal(0, pages["b"].DisposeCount);
    }

    [Fact]
    public void Clear_DisposesExactlyTheOwnedPages_AndIsIdempotent()
    {
        var pages = new Dictionary<string, FakePage>(StringComparer.Ordinal);
        using var cache = new PageViewModelCache(
            page =>
            {
                var fake = new FakePage(page.Id);
                pages.Add(page.Id, fake);
                return fake;
            },
            capacity: 2);

        cache.GetOrCreate(Page("a"));
        cache.GetOrCreate(Page("b"));
        cache.GetOrCreate(Page("c")); // Evicts "a".

        Assert.Equal(1, pages["a"].DisposeCount);

        cache.Clear();

        Assert.Equal(0, cache.Count);
        Assert.Null(cache.ActivePageId);
        Assert.Equal(1, pages["a"].DisposeCount);
        Assert.Equal(1, pages["b"].DisposeCount);
        Assert.Equal(1, pages["c"].DisposeCount);

        // Clearing an empty cache and disposing the cleared cache must not re-dispose anything.
        cache.Clear();
        Assert.All(pages.Values, fake => Assert.Equal(1, fake.DisposeCount));

        // The cache stays usable after Clear (only Dispose closes it).
        var rebuilt = cache.GetOrCreate(Page("d"));
        Assert.IsType<FakePage>(rebuilt);

        cache.Dispose();
        cache.Dispose();
        Assert.All(pages.Values, fake => Assert.Equal(1, fake.DisposeCount));
    }

    [Fact]
    public void Dispose_DisposesEveryOwnedPageOnce_AndRejectsFurtherUse()
    {
        var pages = new Dictionary<string, FakePage>(StringComparer.Ordinal);
        var cache = new PageViewModelCache(page =>
        {
            var fake = new FakePage(page.Id);
            pages.Add(page.Id, fake);
            return fake;
        });

        cache.GetOrCreate(Page("a"));
        cache.GetOrCreate(Page("b"));

        cache.Dispose();

        Assert.Equal(0, cache.Count);
        Assert.All(pages.Values, fake => Assert.Equal(1, fake.DisposeCount));
        Assert.Throws<ObjectDisposedException>(() => cache.GetOrCreate(Page("c")));

        cache.Dispose();
        Assert.All(pages.Values, fake => Assert.Equal(1, fake.DisposeCount));
    }

    [Fact]
    public void FactoryFailure_Propagates_AndDoesNotCacheOrEvict()
    {
        var attempts = 0;
        var evicted = new FakePage("existing");
        using var cache = new PageViewModelCache(
            page =>
            {
                if (page.Id == "broken")
                {
                    attempts++;
                    throw new InvalidOperationException("Simulated page build failure.");
                }

                return page.Id == "existing" ? evicted : new FakePage(page.Id);
            },
            capacity: 1);

        cache.GetOrCreate(Page("existing"));

        var failure = Assert.Throws<InvalidOperationException>(() => cache.GetOrCreate(Page("broken")));

        Assert.Equal("Simulated page build failure.", failure.Message);
        Assert.Equal(1, attempts);
        Assert.Equal(1, cache.Count);
        Assert.True(cache.Contains("existing"));
        Assert.Equal(0, evicted.DisposeCount);

        // A second request retries the factory instead of serving a cached null.
        Assert.Throws<InvalidOperationException>(() => cache.GetOrCreate(Page("broken")));
        Assert.Equal(2, attempts);
    }

    [Fact]
    public void FactoryReturningNull_Throws_AndCachesNothing()
    {
        using var cache = new PageViewModelCache(_ => null!);

        Assert.Throws<InvalidOperationException>(() => cache.GetOrCreate(Page("null")));
        Assert.Equal(0, cache.Count);
        Assert.Null(cache.ActivePageId);
    }

    [Fact]
    public void Constructor_ValidatesItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new PageViewModelCache(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageViewModelCache(_ => new FakePage("x"), capacity: 0));
    }

    private static PageConfig Page(string id) => new() { Id = id, Widgets = [] };

    private sealed class FakePage : IDisposable
    {
        public FakePage(string id) => Id = id;

        public string Id { get; }

        public int DisposeCount { get; private set; }

        public void Dispose() => DisposeCount++;
    }
}
