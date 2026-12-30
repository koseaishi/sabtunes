using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// What the library shows while no playlist is open: all albums, all artists, the albums of one artist or those
/// saved to listen to later, and in which order.
/// </summary>
public sealed partial class LibraryPagesViewModel : ObservableObject
{
    private readonly AlbumCatalog _catalog;
    private readonly PlaylistsViewModel _playlists;
    private readonly PageViewService _views;
    private readonly ToListenService _toListen;
    private readonly ILogger<LibraryPagesViewModel> _logger;

    // Which artists were last looked for. Kept while they are not shown, to find them when they are.
    private AlbumFilter _filter = new("", "", new PageView());

    // While the page with the saved albums opens, which brings its albums itself.
    private bool _isOpeningListenLater;

    // Counts the pages gone to, and the changes to the saved albums, to notice those that come while albums are looked up.
    private int _visit;
    private int _savedVersion;

    // Stays while a playlist is open in front of the page.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArtistsShown))]
    [NotifyPropertyChangedFor(nameof(IsAlbumsShown))]
    [NotifyPropertyChangedFor(nameof(IsAllAlbumsShown))]
    [NotifyPropertyChangedFor(nameof(IsListenLaterShown))]
    [NotifyPropertyChangedFor(nameof(IsArtistsTabLit))]
    private bool _isOnArtists;

    // Whether the grid shows the albums saved to listen to later.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAllAlbumsShown))]
    [NotifyPropertyChangedFor(nameof(IsListenLaterShown))]
    [NotifyPropertyChangedFor(nameof(IsArtistsTabLit))]
    private bool _isOnListenLater;

    // Whether an album in the grid is marked as played. Set with each new album list.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemovePlayedCommand))]
    private bool _hasPlayed;

    // Whose albums the grid shows, or empty for everyone's.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAllAlbumsShown))]
    [NotifyPropertyChangedFor(nameof(IsArtistsTabLit))]
    private string _shownArtist = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArtistCount))]
    private IReadOnlyList<ArtistTileViewModel> _artists = [];

    public LibraryPagesViewModel(
        AlbumCatalog catalog,
        PlaylistsViewModel playlists,
        PageViewService views,
        ViewMenuViewModel viewMenu,
        ToListenService toListen,
        AlbumPageHeaderViewModel header,
        NowPlayingPageViewModel nowPlaying,
        ILogger<LibraryPagesViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(playlists);
        ArgumentNullException.ThrowIfNull(viewMenu);
        ArgumentNullException.ThrowIfNull(toListen);

        _catalog = catalog;
        _playlists = playlists;
        _views = views;
        ViewMenu = viewMenu;
        _toListen = toListen;
        _logger = logger;
        Header = header;
        NowPlaying = nowPlaying;

        // All live as long as the app, so the subscriptions are never removed.
        ViewMenu.ViewChanged += (_, _) => FilterChanged?.Invoke(this, EventArgs.Empty);
        _catalog.Loaded += (_, _) => ViewMenu.OfferFormats(_catalog.Formats);
        _playlists.PropertyChanged += OnPlaylistsPropertyChanged;
        _playlists.LibraryRequested += (_, _) => ShowEveryAlbum();
        _toListen.Changed += OnListenLaterChanged;
        NowPlaying.PropertyChanged += OnNowPlayingChanged;
    }

    /// <summary>
    /// Raised when another artist is picked or the page is to be shown in another way, so the albums and artists have to be
    /// found again.
    /// </summary>
    public event EventHandler? FilterChanged;

    /// <summary>Raised with the albums for the grid when a page found them itself.</summary>
    public event EventHandler<FoundAlbums>? AlbumsFound;

    /// <summary>Gets the top of the page while it shows albums.</summary>
    public AlbumPageHeaderViewModel Header { get; }

    /// <summary>Gets the menu that says how the page is shown.</summary>
    public ViewMenuViewModel ViewMenu { get; }

    /// <summary>Gets the page with the playing song. It covers all the others, and going to one of them closes it.</summary>
    public NowPlayingPageViewModel NowPlaying { get; }

    /// <summary>Gets how many artists are shown, in words.</summary>
    public string ArtistCount => LibraryStatus.CountArtists(Artists.Count);

    public bool IsArtistsShown => IsOnArtists && _playlists.IsLibraryShown;

    /// <summary>Gets whether the album grid is shown, with everyone's albums or one artist's.</summary>
    public bool IsAlbumsShown => !IsOnArtists && _playlists.IsLibraryShown;

    public bool IsAllAlbumsShown => IsAlbumsShown && ShownArtist.Length == 0 && !IsOnListenLater;

    public bool IsListenLaterShown => IsAlbumsShown && IsOnListenLater;

    /// <summary>Gets whether all artists or the albums of one are shown.</summary>
    public bool IsArtistsTabLit => _playlists.IsLibraryShown && !IsAllAlbumsShown && !IsListenLaterShown;

    /// <summary>Goes from the artists to the albums, whichever the grid has.</summary>
    public void LeaveArtists()
    {
        _visit++;
        IsOnArtists = false;
        NowPlaying.Close();
    }

    /// <summary>Leaves an artist's or the saved albums for all of them.</summary>
    public void ShowEveryAlbum()
    {
        LeaveArtists();
        IsOnListenLater = false;
        ShownArtist = "";
    }

    /// <summary>Goes to the page with all albums, and has it show every format if the album would be missing otherwise.</summary>
    /// <param name="tile">The album to be found there.</param>
    /// <returns>A task that completes once the change is stored.</returns>
    public Task ShowEveryAlbumWithAsync(AlbumTileViewModel tile)
    {
        ShowEveryAlbum();
        return CreateFilter("").HasFormat(tile)
            ? Task.CompletedTask
            : _views.ChangeAsync(PageKeys.Albums, view => view with { Formats = AudioFormats.None });
    }

    /// <summary>Gets which albums belong in the grid.</summary>
    /// <param name="search">What to look for, or empty for everything.</param>
    /// <returns>The filter that finds them.</returns>
    public AlbumFilter CreateFilter(string search) =>
        new(search, ShownArtist, _views.Get(GridPage)) { IsListenLater = IsOnListenLater };

    /// <summary>Finds the artists again. While their page is not the one open, they wait until it is.</summary>
    /// <param name="search">What to look for in their albums, or empty for everything.</param>
    /// <returns>A task that completes once they are shown.</returns>
    public async Task RefreshArtistsAsync(string search)
    {
        var filter = new AlbumFilter(search, "", _views.Get(PageKeys.Artists));
        var isOther = filter != _filter;
        if (IsOnArtists && search.Length > 0 && search != _filter.Search)
        {
            // What was found is on their page. Searching among albums goes to those, which closes it as well.
            NowPlaying.Close();
        }

        _filter = filter;
        if (!IsOnArtists && isOther)
        {
            // Or their page would open with the ones from another search.
            Artists = [];
        }

        // The same artists are not shown anew: the grid would lose its place and draw every tile again. Nor are those
        // of a filter that changed meanwhile.
        if (IsOnArtists && await _catalog.FindArtistsAsync(filter) is { } artists
            && filter == _filter && !artists.SequenceEqual(Artists))
        {
            Artists = artists;
        }
    }

    // The albums stay as they are, so their grid keeps its place. Concurrent: the tab must not go dead meanwhile.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ShowArtistsAsync()
    {
        _visit++;
        _playlists.SelectedItem = null;
        IsOnArtists = true;
        IsOnListenLater = false;
        ShownArtist = "";
        NowPlaying.Close();
        return RefreshArtistsAsync(_filter.Search);
    }

    // The page opens with its albums already in it: it would show the ones from before for a moment.
    // Concurrent: a click counts also while an earlier one is given up.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ShowListenLaterAsync()
    {
        var visit = ++_visit;
        IReadOnlyList<AlbumTileViewModel>? tiles;
        int savedVersion;
        do
        {
            // Again when another search came first, or an album was saved meanwhile.
            savedVersion = _savedVersion;
            tiles = await FindListenLaterAsync();
            if (visit != _visit)
            {
                // The page that is open now is found again: looking for these gave up its search and marked its albums.
                FilterChanged?.Invoke(this, EventArgs.Empty);
                return;
            }
        }
        while (tiles is null || savedVersion != _savedVersion);

        _isOpeningListenLater = true;
        try
        {
            IsOnListenLater = true;
            ShownArtist = "";
        }
        finally
        {
            _isOpeningListenLater = false;
        }

        AlbumsFound?.Invoke(this, new FoundAlbums(tiles, IsNewPage: true));
        _playlists.SelectedItem = null;
        IsOnArtists = false;
        NowPlaying.Close();
    }

    [RelayCommand(CanExecute = nameof(HasPlayed))]
    private Task RemovePlayedAsync(IReadOnlyList<AlbumTileViewModel>? shown) => shown is null
        ? Task.CompletedTask
        : _toListen.RemovePlayedAlbumsAsync(shown.Select(tile => tile.Album.Key).ToHashSet(StringComparer.Ordinal));

    private Task<IReadOnlyList<AlbumTileViewModel>?> FindListenLaterAsync() =>
        _catalog.FindAsync(new AlbumFilter(_filter.Search, "", _views.Get(PageKeys.ListenLater)) { IsListenLater = true });

    // async void: event handler. Errors are logged; the page then keeps showing what it did.
    private async void OnListenLaterChanged(object? sender, EventArgs e)
    {
        _savedVersion++;
        try
        {
            if (IsOnListenLater && await FindListenLaterAsync() is { } tiles && IsOnListenLater)
            {
                AlbumsFound?.Invoke(this, new FoundAlbums(tiles, IsNewPage: false));
            }
        }
        catch (Exception ex)
        {
            LogNotRefreshed(ex);
        }
    }

    partial void OnShownArtistChanged(string value)
    {
        if (value.Length > 0)
        {
            _visit++;
            IsOnListenLater = false;
        }

        OnPageChanged();
    }

    partial void OnIsOnListenLaterChanged(bool value) => OnPageChanged();

    partial void OnIsOnArtistsChanged(bool value) => ShowInMenu();

    // The page the grid has, also while it is behind the artists.
    private string GridPage => IsOnListenLater
        ? PageKeys.ListenLater
        : ShownArtist.Length > 0 ? PageKeys.AlbumsOf(ShownArtist) : PageKeys.Albums;

    /// <summary>Lets the menu show the open page as the settings have it.</summary>
    public void ShowInMenu() => ViewMenu.Show(IsOnArtists ? PageKeys.Artists : GridPage);

    private void OnPageChanged()
    {
        Header.Show(GridPage, ShownArtist);
        ShowInMenu();

        if (!_isOpeningListenLater)
        {
            FilterChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnNowPlayingChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Gone to like any other page, so one that is still being opened must not come after it.
        if (e.PropertyName == nameof(NowPlayingPageViewModel.IsOpen) && NowPlaying.IsOpen)
        {
            _visit++;
        }
    }

    private void OnPlaylistsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlaylistsViewModel.IsLibraryShown))
        {
            _visit++;
            if (_playlists.IsPlaylistShown)
            {
                NowPlaying.Close();
            }

            OnPropertyChanged(nameof(IsArtistsShown));
            OnPropertyChanged(nameof(IsAlbumsShown));
            OnPropertyChanged(nameof(IsAllAlbumsShown));
            OnPropertyChanged(nameof(IsListenLaterShown));
            OnPropertyChanged(nameof(IsArtistsTabLit));
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not show the albums saved to listen to later again")]
    private partial void LogNotRefreshed(Exception exception);
}
