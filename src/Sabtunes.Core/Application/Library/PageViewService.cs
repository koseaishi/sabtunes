using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Core.Application.Library;

/// <summary>
/// How pages are shown. All pages with albums or artists share one view and all playlists another, except for pages the user
/// gave a view of their own.
/// </summary>
/// <remarks>Use it from the UI thread: its event is raised there.</remarks>
public sealed class PageViewService
{
    private readonly UserSettingsService _settings;

    /// <summary>Initializes a new instance of the <see cref="PageViewService"/> class.</summary>
    /// <param name="settings">Keeps the views.</param>
    public PageViewService(UserSettingsService settings)
    {
        _settings = settings;
    }

    /// <summary>Raised when a view changed.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets how a page is shown.</summary>
    /// <param name="page">The page, one of <see cref="PageKeys"/>.</param>
    /// <returns>Its own view, or the shared one.</returns>
    public PageView Get(string page) => Find(_settings.Current, page);

    /// <summary>Tells whether a page has a view of its own.</summary>
    /// <param name="page">The page.</param>
    /// <returns><see langword="false"/> while it follows the shared view.</returns>
    public bool HasOwn(string page) => _settings.Current.OwnPageViews.ContainsKey(page);

    /// <summary>Changes a page's own view, or the shared one while it has none.</summary>
    /// <param name="page">The page.</param>
    /// <param name="change">Makes the new view.</param>
    /// <returns>A task that completes once it is stored.</returns>
    public Task ChangeAsync(string page, Func<PageView, PageView> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return UpdateAsync(settings =>
        {
            var changed = change(Find(settings, page));
            if (settings.OwnPageViews.ContainsKey(page))
            {
                return WithOwn(settings, page, changed);
            }

            return PageKeys.IsPlaylist(page) ? settings with { PlaylistView = changed } : settings with { AlbumView = changed };
        });
    }

    /// <summary>Gives a page a view of its own, which starts as it looks now, or lets it follow the shared one again.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once it is stored.</returns>
    public Task ToggleOwnAsync(string page) => UpdateAsync(settings => settings.OwnPageViews.ContainsKey(page)
        ? WithoutOwn(settings, page)
        : WithOwn(settings, page, Find(settings, page)));

    /// <summary>Lets a page follow the shared view again.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once it is stored.</returns>
    public Task ShareAsync(string page) => UpdateAsync(settings => WithoutOwn(settings, page));

    private static UserSettings WithOwn(UserSettings settings, string page, PageView view) => settings with
    {
        OwnPageViews = new Dictionary<string, PageView>(settings.OwnPageViews, StringComparer.Ordinal) { [page] = view },
    };

    private static UserSettings WithoutOwn(UserSettings settings, string page) => settings with
    {
        OwnPageViews = settings.OwnPageViews.Where(own => own.Key != page).ToDictionary(StringComparer.Ordinal),
    };

    private static PageView Find(UserSettings settings, string page)
    {
        if (settings.OwnPageViews.TryGetValue(page, out var own))
        {
            return own;
        }

        // Before there were views, only the order was kept.
        return PageKeys.IsPlaylist(page)
            ? settings.PlaylistView
            : settings.AlbumView ?? new PageView { Order = Enum.TryParse<AlbumSortOrder>(settings.AlbumSort, out var order) ? order : AlbumSortOrder.Artist };
    }

    private async Task UpdateAsync(Func<UserSettings, UserSettings> change)
    {
        await Task.Run(() => _settings.Update(change)).ConfigureAwait(true);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
