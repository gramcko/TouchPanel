using TouchPanel.Config;

namespace TouchPanel.ViewModels.Paging;

/// <summary>The kind of page build the composition root is performing (user-requested page caching).</summary>
public enum PageCacheReason
{
    /// <summary>
    /// A normal-mode user page switch: the active page may come from the cache so its widget state
    /// survives leaving and returning to the page.
    /// </summary>
    UserSwitch,

    /// <summary>
    /// A configuration apply (hot reload/import, settings/pages changes, edit-mode save or exit,
    /// page-open flows): the whole cache is cleared first, so widget config mutations can never be
    /// hidden behind a stale cached page.
    /// </summary>
    Apply,

    /// <summary>
    /// A page change made while an edit session is active or deliberately suspended: edit sessions
    /// mutate widget config live, so the cache is cleared and a fresh page is built.
    /// </summary>
    EditSession,
}

/// <summary>
/// Applies the page-cache policy used by the composition root (user-requested page caching):
/// normal-mode user switches reuse cached pages, while every apply/edit-session path clears the
/// cache and builds a fresh active page.
/// </summary>
/// <remarks>
/// This is the seam the <c>App</c> composition root drives; it keeps the reuse/rebuild decision
/// testable without WPF or an application instance. Like <see cref="PageViewModelCache"/> it is
/// UI-thread affine, has no WPF dependency, and owns the pages through the cache.
/// </remarks>
public sealed class PageCacheCoordinator : IDisposable
{
    private readonly PageViewModelCache _cache;

    /// <summary>
    /// Initializes a new instance of the <see cref="PageCacheCoordinator"/> class.
    /// </summary>
    /// <param name="cache">The cache this coordinator owns and clears; must not be <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="cache"/> is <see langword="null"/>.</exception>
    public PageCacheCoordinator(PageViewModelCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        _cache = cache;
    }

    /// <summary>Gets the number of pages currently cached (active plus inactive).</summary>
    public int CachedPageCount => _cache.Count;

    /// <summary>
    /// Selects the cache policy for one page build: normal-mode user switches reuse, every apply or
    /// edit-session/suspended page change rebuilds.
    /// </summary>
    /// <param name="animate">Whether the composition root is presenting a user page switch (animated path).</param>
    /// <param name="editModeActive">Whether an edit session currently owns the panel.</param>
    /// <param name="editSessionSuspended">Whether an edit-mode page change deliberately suspended the session.</param>
    /// <returns>The reason the composition root passes to <see cref="GetActivePage"/>.</returns>
    public static PageCacheReason ResolveReason(
        bool animate,
        bool editModeActive,
        bool editSessionSuspended)
    {
        if (!animate)
        {
            return PageCacheReason.Apply;
        }

        return editModeActive || editSessionSuspended
            ? PageCacheReason.EditSession
            : PageCacheReason.UserSwitch;
    }

    /// <summary>
    /// Resolves and returns the active page of <paramref name="config"/>. A
    /// <see cref="PageCacheReason.UserSwitch"/> reuses a cached page when possible; every other
    /// reason clears the cache first and builds a fresh page.
    /// </summary>
    /// <param name="config">The effective configuration whose active page is presented.</param>
    /// <param name="reason">The page-build reason that selects the reuse/rebuild policy.</param>
    /// <param name="created"><see langword="true"/> when a fresh page was built.</param>
    /// <returns>The page to display.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="config"/> is <see langword="null"/>.</exception>
    public PageViewModel GetActivePage(PanelConfig config, PageCacheReason reason, out bool created)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (reason != PageCacheReason.UserSwitch)
        {
            _cache.Clear();
        }

        var page = PageViewModel.ResolveActivePage(config);
        return (PageViewModel)_cache.GetOrCreate(page, out created);
    }

    /// <summary>
    /// Clears the cache, disposing every cached page. Called when the running configuration instance
    /// is replaced and on shutdown, so no page built from a previous configuration survives.
    /// </summary>
    public void Invalidate() => _cache.Clear();

    /// <inheritdoc />
    public void Dispose() => _cache.Dispose();
}
