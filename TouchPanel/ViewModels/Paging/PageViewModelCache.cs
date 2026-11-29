using System.Diagnostics.CodeAnalysis;
using TouchPanel.Config;

namespace TouchPanel.ViewModels.Paging;

/// <summary>
/// Bounded LRU cache of built page view models (user-requested page caching). Repeated visits to a
/// page return the same instance, so a normal-mode page switch no longer rebuilds every widget view
/// model and no longer disposes the outgoing page.
/// </summary>
/// <remarks>
/// <para>
/// <b>UI-thread affine.</b> The cache performs no synchronization and takes no dispatcher: page view
/// models create and update WPF-bound state, so the owner calls every member on the UI thread. The
/// cache itself has no WPF dependency; it only owns <see cref="IDisposable"/> pages.
/// </para>
/// <para>
/// <b>Policy.</b> Entries are keyed by <see cref="PageConfig.Id"/> (ordinal) and ordered by use: the
/// most recently requested page is the active one and is never evicted. When adding a page exceeds
/// <see cref="Capacity"/>, the least-recently-used <i>inactive</i> entry is disposed and removed. A
/// capacity of one therefore still keeps the newly active page: the previous page became inactive
/// and is the eviction candidate.
/// </para>
/// <para>
/// <b>Ownership.</b> The cache disposes every page it evicts and, on <see cref="Clear"/>/
/// <see cref="Dispose"/>, every page it still holds. Callers only clear where a fresh page is about
/// to replace the displayed one (configuration apply, edit-session boundary, shutdown), so the
/// currently visible page is never torn down while it remains on screen.
/// </para>
/// <para>
/// <b>Trade-offs.</b> Inactive cached pages keep their widget subscriptions, including the ~1 Hz
/// telemetry feed, until they are evicted, cleared, or the cache is disposed; the capacity bounds
/// that cost (four pages by default). Keeping the instances also means runtime-only widget state
/// (for example a slider's current position) survives leaving and returning to a page, which is the
/// intended behaviour change. Persisted Toggle state is unaffected: it still loads per page/widget
/// when a page is built and writes on activation.
/// </para>
/// </remarks>
public sealed class PageViewModelCache : IDisposable
{
    /// <summary>Default maximum number of cached pages (the active page plus up to three inactive pages).</summary>
    public const int DefaultCapacity = 4;

    private readonly Func<PageConfig, IDisposable> _factory;
    private readonly Dictionary<string, LinkedListNode<Entry>> _entries = new(StringComparer.Ordinal);
    private readonly LinkedList<Entry> _order = new();

    private string? _activePageId;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="PageViewModelCache"/> class.
    /// </summary>
    /// <param name="factory">Builds the page for one config the first time it is requested; must not
    /// return <see langword="null"/> and must not be <see langword="null"/>.</param>
    /// <param name="capacity">Maximum number of cached pages; must be at least one.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="factory"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="capacity"/> is less than one.</exception>
    public PageViewModelCache(Func<PageConfig, IDisposable> factory, int capacity = DefaultCapacity)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _factory = factory;
        Capacity = capacity;
    }

    /// <summary>Gets the maximum number of cached pages.</summary>
    public int Capacity { get; }

    /// <summary>Gets the number of pages currently cached (active plus inactive).</summary>
    public int Count => _entries.Count;

    /// <summary>Gets the id of the most recently requested page, or <see langword="null"/> when empty.</summary>
    public string? ActivePageId => _activePageId;

    /// <summary>
    /// Returns the cached page for <paramref name="page"/>, building it through the factory the first
    /// time. Marks the page active and most recently used.
    /// </summary>
    /// <param name="page">The page to resolve; must not be <see langword="null"/>.</param>
    /// <returns>The cached or newly built page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the cache was disposed.</exception>
    public IDisposable GetOrCreate(PageConfig page) => GetOrCreate(page, out _);

    /// <summary>
    /// Returns the cached page for <paramref name="page"/>, building it through the factory the first
    /// time. Marks the page active and most recently used. A factory failure propagates and leaves
    /// the cache unchanged (no entry and no eviction), so a later request can retry.
    /// </summary>
    /// <param name="page">The page to resolve; must not be <see langword="null"/>.</param>
    /// <param name="created"><see langword="true"/> when the factory built the page, <see langword="false"/> when it came from the cache.</param>
    /// <returns>The cached or newly built page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the cache was disposed.</exception>
    public IDisposable GetOrCreate(PageConfig page, out bool created)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(page);

        var key = page.Id;
        if (_entries.TryGetValue(key, out var existing))
        {
            _order.Remove(existing);
            _order.AddLast(existing);
            _activePageId = key;
            created = false;
            return existing.Value.Page;
        }

        // Build before touching the cache: a failure (or a misbehaving factory returning null) must
        // not leave a placeholder entry, evict a page, or change the active page.
        var built = _factory(page)
            ?? throw new InvalidOperationException($"The page factory returned no page for '{key}'.");

        var node = _order.AddLast(new Entry(key, built));
        _entries.Add(key, node);
        _activePageId = key;
        created = true;
        Trim();

        return built;
    }

    /// <summary>Gets a value indicating whether the page id currently has a cached page.</summary>
    /// <param name="pageId">The page id to look up; must not be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the page is cached.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pageId"/> is <see langword="null"/>.</exception>
    public bool Contains(string pageId)
    {
        ArgumentNullException.ThrowIfNull(pageId);
        return _entries.ContainsKey(pageId);
    }

    /// <summary>
    /// Gets the cached page for <paramref name="pageId"/> without changing its use order or the
    /// active page. Exposed for diagnostics and tests.
    /// </summary>
    /// <param name="pageId">The page id to look up; must not be <see langword="null"/>.</param>
    /// <param name="page">The cached page when found.</param>
    /// <returns><see langword="true"/> when the page is cached.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pageId"/> is <see langword="null"/>.</exception>
    public bool TryGet(string pageId, [NotNullWhen(true)] out IDisposable? page)
    {
        ArgumentNullException.ThrowIfNull(pageId);

        if (_entries.TryGetValue(pageId, out var node))
        {
            page = node.Value.Page;
            return true;
        }

        page = null;
        return false;
    }

    /// <summary>
    /// Disposes every cached page and empties the cache, including the active page. Only call this
    /// where a fresh page is about to be built or the owner is shutting down, so the displayed page
    /// is not torn down while it stays on screen. Safe to call repeatedly and after
    /// <see cref="Dispose"/>; idempotent per page.
    /// </summary>
    public void Clear()
    {
        if (_entries.Count == 0)
        {
            _activePageId = null;
            return;
        }

        var pages = _order.Select(entry => entry.Page).ToArray();
        _entries.Clear();
        _order.Clear();
        _activePageId = null;

        foreach (var page in pages)
        {
            DisposePage(page);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Disposes every cached page (same ownership as <see cref="Clear"/>) and marks the cache
    /// disposed. Idempotent; a later <see cref="GetOrCreate(PageConfig)"/> throws
    /// <see cref="ObjectDisposedException"/>.
    /// </remarks>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Clear();
        GC.SuppressFinalize(this);
    }

    private void Trim()
    {
        while (_entries.Count > Capacity)
        {
            // The active page is never a candidate; with capacity 1 the previously active page is
            // already inactive by the time it reaches this loop and is therefore evicted.
            var candidate = _order.First;
            while (candidate is not null && string.Equals(candidate.Value.PageId, _activePageId, StringComparison.Ordinal))
            {
                candidate = candidate.Next;
            }

            if (candidate is null)
            {
                return;
            }

            _order.Remove(candidate);
            _entries.Remove(candidate.Value.PageId);
            DisposePage(candidate.Value.Page);
        }
    }

    private static void DisposePage(IDisposable page)
    {
        try
        {
            page.Dispose();
        }
        catch (Exception)
        {
            // Disposal is best-effort: one stubborn page must not leak the rest of the cache or
            // break a page change. Page view models are designed not to throw here.
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private readonly record struct Entry(string PageId, IDisposable Page);
}
