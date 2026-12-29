using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The menu at the top right of a page that says how it is shown: its order, its
/// formats and its headers, for this page or for all.
/// </summary>
public sealed partial class ViewMenuViewModel : ObservableObject, IDisposable
{
    private readonly PageViewService _views;
    private string _page = PageKeys.Albums;

    // Only these are offered.
    private AudioFormats _libraryFormats;

    public ViewMenuViewModel(PageViewService views)
    {
        ArgumentNullException.ThrowIfNull(views);
        _views = views;
        _views.Changed += OnViewsChanged;
    }

    /// <summary>Raised when the page is to be shown in another way. Not raised when another page is opened.</summary>
    public event EventHandler? ViewChanged;

    /// <summary>Gets how the page is shown.</summary>
    public PageView View { get; private set; } = new();

    /// <summary>Gets whether changes count for this page only.</summary>
    public bool IsOwn { get; private set; }

    /// <summary>Gets for which pages a change counts while this one has no view of its own.</summary>
    public string ScopeHint => IsOwn
        ? Phrase.Of("Changes count for this page only.")
        : IsPlaylist ? Phrase.Of("Changes count for all playlists.") : Phrase.Of("Changes count for all pages with albums and artists.");

    /// <summary>Gets whether the page can be divided by headers: when it shows albums or artists, sorted.</summary>
    public bool CanHaveGroups => !IsPlaylist || (View.ShowsAlbums && View.Order is not null);

    /// <summary>Gets whether a playlist is shown in another order than its own. A place in it then says nothing.</summary>
    public bool IsRearranged => IsPlaylist && (View.ShowsAlbums || View.Order is not null);

    public IReadOnlyList<SortChoice> SortChoices { get; private set; } = [];

    /// <summary>Gets the formats the page can be limited to: those there are in the library.</summary>
    public IReadOnlyList<FormatChoice> FormatChoices { get; private set; } = [];

    /// <summary>Gets whether there are formats to choose from. The songs of a playlist are never hidden.</summary>
    public bool HasFormatChoices => FormatChoices.Count > 1;

    /// <summary>Gets whether albums are hidden because of their format.</summary>
    public bool IsFiltered => !IsPlaylist && View.Formats != AudioFormats.None;

    public bool IsPlaylist => PageKeys.IsPlaylist(_page);

    /// <summary>Follows the window to a page.</summary>
    /// <param name="page">The page, one of <see cref="PageKeys"/>.</param>
    public void Show(string page)
    {
        _page = page;
        Refresh();
    }

    /// <summary>Offers the formats there are.</summary>
    /// <param name="formats">The formats of all songs in the library.</param>
    public void OfferFormats(AudioFormats formats)
    {
        _libraryFormats = formats;
        Refresh();
    }

    /// <summary>Forgets the view of a page that is gone.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once that is stored.</returns>
    public Task ForgetAsync(string page) => _views.HasOwn(page) ? _views.ShareAsync(page) : Task.CompletedTask;

    public void Dispose() => _views.Changed -= OnViewsChanged;

    // Concurrent, like the others: a switch must not go gray while the last change is written.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task SortAsync(SortChoice? choice) =>
        choice is null ? Task.CompletedTask : _views.ChangeAsync(_page, view => view with { Order = choice.Order });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task PickFormatsAsync(FormatChoice? choice) =>
        choice is null ? Task.CompletedTask : _views.ChangeAsync(_page, view => view with { Formats = choice.Formats });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleOwnAsync() => _views.ToggleOwnAsync(_page);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleAlbumsAsync() => _views.ChangeAsync(_page, view => view with { ShowsAlbums = !view.ShowsAlbums });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleGroupsAsync() => _views.ChangeAsync(_page, view => view with { ShowsGroups = !view.ShowsGroups });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleFewGroupsAsync() => _views.ChangeAsync(_page, view => view with { SkipsFewGroups = !view.SkipsFewGroups });

    private void OnViewsChanged(object? sender, EventArgs e)
    {
        var before = View;
        Refresh();
        if (View != before)
        {
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Refresh()
    {
        View = _views.Get(_page);
        IsOwn = _views.HasOwn(_page);
        SortChoices = CreateSortChoices().ToList();
        FormatChoices = IsPlaylist ? [] : CreateFormatChoices().ToList();

        // Everything at once.
        OnPropertyChanged(string.Empty);
    }

    private IEnumerable<SortChoice> CreateSortChoices()
    {
        if (IsPlaylist)
        {
            yield return new SortChoice(null, Phrase.Of("Own order"), Phrase.Of("As the playlist was put together"), View.Order is null);
        }

        foreach (var option in AlbumSortOption.All)
        {
            var isOnArtists = _page == PageKeys.Artists;
            var hint = isOnArtists ? option.ArtistHint : option.AlbumHint;
            if (hint is not null)
            {
                var order = isOnArtists ? View.ArtistOrder : View.Order;
                yield return new SortChoice(option.Order, Phrase.Of(option.Label), Phrase.Of(hint), option.Order == order);
            }
        }
    }

    // The one that is picked stays, also when its last song is gone: it says why the page is empty.
    private IEnumerable<FormatChoice> CreateFormatChoices() =>
        from choice in ViewModels.FormatChoices.All
        let isPicked = choice.Value == View.Formats
        where isPicked || choice.Value == AudioFormats.None || (choice.Value & _libraryFormats) != AudioFormats.None
        select new FormatChoice(choice.Value, choice.Label, isPicked);
}
