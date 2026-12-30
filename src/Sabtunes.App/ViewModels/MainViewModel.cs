using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Scrobbling;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The main window: library folders, scanning, the album grid with search and sort, and the session
/// restored at start.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly LibraryScanService _scanService;
    private readonly ArtworkService _artworkService;
    private readonly ILibraryRepository _repository;
    private readonly AlbumCatalog _catalog;
    private readonly UserSettingsService _settings;
    private readonly PlaybackSessionService _session;
    private readonly SessionSaver _sessionSaver;
    private readonly ScrobbleService _scrobbling;
    private readonly IFolderPicker _folderPicker;
    private readonly IMessenger _messenger;
    private readonly ILogger<MainViewModel> _logger;

    // While the grid's list is replaced, the ListView clears its selection; that must not close the album panel.
    private bool _isReplacingAlbums;

    // While the search and the artist change together.
    private bool _isGoingToArtist;

    // The part of the catalog that is shown.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AlbumCount))]
    private IReadOnlyList<AlbumTileViewModel> _albums = [];

    [ObservableProperty]
    private AlbumTileViewModel? _selectedAlbum;

    [ObservableProperty]
    private IReadOnlyList<string> _musicFolders = [];

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveFolderCommand))]
    private bool _isScanning;

    // Library actions stay disabled until the database and settings are loaded.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(RescanCommand))]
    private bool _isInitialized;

    public MainViewModel(
        LibraryScanService scanService,
        ArtworkService artworkService,
        ILibraryRepository repository,
        AlbumCatalog catalog,
        UserSettingsService settings,
        PlaybackSessionService session,
        SessionSaver sessionSaver,
        ScrobbleService scrobbling,
        IFolderPicker folderPicker,
        IMessenger messenger,
        PlayerViewModel player,
        AlbumDetailsViewModel albumDetails,
        NowPlayingViewModel nowPlaying,
        QueueViewModel queue,
        PanelLayoutViewModel layout,
        PlaylistsViewModel playlists,
        LibraryPagesViewModel pages,
        PinsViewModel pins,
        LibraryToolsViewModel tools,
        ILogger<MainViewModel> logger)
    {
        Player = player;
        AlbumDetails = albumDetails;
        NowPlaying = nowPlaying;
        Queue = queue;
        Layout = layout;
        Playlists = playlists;
        Pages = pages;
        Pins = pins;
        Tools = tools;
        _scanService = scanService;
        _artworkService = artworkService;
        _repository = repository;
        _catalog = catalog;
        _settings = settings;
        _session = session;
        _sessionSaver = sessionSaver;
        _scrobbling = scrobbling;
        _folderPicker = folderPicker;
        _messenger = messenger;
        _logger = logger;

        _messenger.Register<MainViewModel, ShowAlbumMessage>(this, static (self, message) => self.ShowAlbumCommand.Execute(message.AlbumKey));
        Pages.FilterChanged += (_, _) => RefilterAlbums();
        Pages.AlbumsFound += (_, found) => ReplaceAlbums(!found.IsNewPage && found.Albums.SequenceEqual(Albums) ? Albums : found.Albums);
        _messenger.Register<MainViewModel, CoverChosenMessage>(this, static (self, message) => _ = self.RescanAfterEditAsync());
        _messenger.Register<MainViewModel, ScanRequestedMessage>(this, static (self, message) => _ = self.RescanAfterEditAsync(message.Ended));
        _messenger.Register<MainViewModel, TagsChangedMessage>(this, static (self, message) => _ = self.RescanAfterEditAsync());
    }

    /// <summary>Raised when an album was opened from elsewhere, so the view scrolls the grid to it.</summary>
    public event EventHandler<ShownAlbum>? AlbumShown;

    public PlayerViewModel Player { get; }

    public AlbumDetailsViewModel AlbumDetails { get; }

    public NowPlayingViewModel NowPlaying { get; }

    public QueueViewModel Queue { get; }

    public PanelLayoutViewModel Layout { get; }

    public PlaylistsViewModel Playlists { get; }

    public LibraryPagesViewModel Pages { get; }

    public PinsViewModel Pins { get; }

    public LibraryToolsViewModel Tools { get; }

    /// <summary>Gets how many albums the grid shows, in words.</summary>
    public string AlbumCount => LibraryStatus.CountAlbums(Albums.Count);

    /// <summary>Stops any running scan; called when the window closes.</summary>
    public void CancelBackgroundWork() => RescanCommand.Cancel();

    /// <summary>Saves the window placement, volume and queue for the next start.</summary>
    /// <param name="placements">Where the window is.</param>
    public void SaveSession(WindowPlacements placements)
    {
        if (IsInitialized)
        {
            _sessionSaver.Save(placements);
        }
        else
        {
            _sessionSaver.SaveWindow(placements);
        }
    }

    /// <summary>Gets or sets whether albums are being selected without opening them (set by the view).</summary>
    public bool IsSelectingOnly { get; set; }

    // A click on an album opens it in the album panel; a selection box or a right click leaves the panel as it is.
    partial void OnSelectedAlbumChanged(AlbumTileViewModel? value)
    {
        if (!_isReplacingAlbums && !IsSelectingOnly)
        {
            AlbumDetails.ShowCommand.Execute(value);
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        // Search looks through the library, so typing leaves an open playlist or artist. The page with all artists stays.
        if (value.Length > 0 && !Pages.IsArtistsShown)
        {
            Playlists.ShowLibraryCommand.Execute(null);
        }

        AlbumDetails.SetSearch(value);
        RefilterAlbums();
    }

    // async void: called from event handlers. Errors are logged so typing never takes the app down.
    private async void RefilterAlbums()
    {
        if (_isGoingToArtist)
        {
            return;
        }

        try
        {
            await ApplyFilterAsync();
        }
        catch (Exception ex)
        {
            LogFilterFailed(ex);
        }
    }

    [RelayCommand]
    private void CloseAlbum()
    {
        // The panel can be open with nothing selected, and then clearing the selection does not close it.
        SelectedAlbum = null;
        AlbumDetails.ShowCommand.Execute(null);
    }

    // From an artist's name anywhere in the window. Among the artist's own albums it leads nowhere.
    [RelayCommand(CanExecute = nameof(CanShowArtist), AllowConcurrentExecutions = true)]
    private Task ShowArtistAsync(string? artist)
    {
        _isGoingToArtist = true;
        try
        {
            SearchText = "";
            Pages.ShownArtist = artist ?? "";
        }
        finally
        {
            _isGoingToArtist = false;
        }

        // Before their page opens: it would show the albums from before for a moment.
        var tiles = _catalog.FindOwnAlbums(Pages.CreateFilter(""));
        if (tiles.Count > 0)
        {
            ReplaceAlbums(tiles);
        }

        Playlists.SelectedItem = null;
        Pages.LeaveArtists();
        return tiles.Count > 0 ? Pages.RefreshArtistsAsync("") : ApplyFilterAsync();
    }

    private bool CanShowArtist(string? artist) =>
        !string.IsNullOrEmpty(artist)
        && (Playlists.IsPlaylistShown || Pages.NowPlaying.IsOpen || !string.Equals(artist, Pages.ShownArtist, StringComparison.OrdinalIgnoreCase));

    // From an album's name, or its cover in a playlist. The page stays: only the panel opens, and a grid that has the album
    // shows where it is.
    [RelayCommand]
    private void PreviewAlbum(object? album)
    {
        var songs = Playlists.View.Albums.FindSongs(album);
        if (_catalog.Find(songs is [var first, ..] ? first.AlbumKey : album as string) is not { } tile)
        {
            return;
        }

        if (Pages.IsAlbumsShown && Albums.Contains(tile))
        {
            ShowAlbumCommand.Execute(tile.Album.Key);
        }
        else
        {
            Pages.NowPlaying.Close();
            AlbumDetails.OpenPartCommand.Execute(new AlbumPart(tile, songs.Select(song => song.Path)));
        }
    }

    // From "Go to album" and pins. What hides the album from the grid is cleared first.
    [RelayCommand]
    private async Task ShowAlbumAsync(string? albumKey)
    {
        if (_catalog.Find(albumKey) is not { } tile)
        {
            return;
        }

        var isArriving = !Pages.IsAlbumsShown || !Albums.Contains(tile);
        Playlists.SelectedItem = null;
        Pages.LeaveArtists();
        if (!Albums.Contains(tile))
        {
            SearchText = "";
            await Pages.ShowEveryAlbumWithAsync(tile);
            await ApplyFilterAsync();
        }

        SelectedAlbum = tile;

        // An album picked by box selection is selected already, without its panel; then the line above does nothing.
        AlbumDetails.OpenCommand.Execute(tile);
        AlbumShown?.Invoke(this, new ShownAlbum(tile, isArriving));
    }

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    [RelayCommand]
    private async Task InitializeAsync()
    {
        StatusText = LibraryStatus.Loading;
        var settings = await Task.Run(() =>
        {
            _repository.Initialize();
            return _settings.Current;
        });

        _scrobbling.Start();
        MusicFolders = settings.MusicFolders;
        await Player.RestoreAsync(settings);
        Pages.ShowInMenu();
        await Tools.Ratings.LoadAsync();
        await ReloadAlbumsAsync();
        await Playlists.LoadAsync();
        await _session.RestoreAsync(settings.Session);
        IsInitialized = true;
        await StartRescanAsync();
    }

    // ExecuteAsync ignores CanExecute and cancels a running execution, so never call it while a scan runs.
    private Task StartRescanAsync() =>
        RescanCommand.IsRunning
            ? RescanCommand.ExecutionTask ?? Task.CompletedTask
            : RescanCommand.ExecuteAsync(null);

    // A scan already running may be past the edited files or the albums with a new cover, so it does not count.
    private async Task RescanAfterEditAsync(Action? ended = null)
    {
        try
        {
            if (RescanCommand.ExecutionTask is { IsCompleted: false } running)
            {
                // Not awaited itself: its failure is reported where it was started.
                await Task.WhenAny(running);
            }

            await StartRescanAsync();
        }
        finally
        {
            ended?.Invoke();
        }
    }

    // One command for the whole library (no parameter) and for the grid's selected albums, so the two never run
    // at the same time and share the Cancel button.
    [RelayCommand(IncludeCancelCommand = true, CanExecute = nameof(IsInitialized))]
    private async Task RescanAsync(object? albums, CancellationToken cancellationToken)
    {
        var albumIds = Selection.AlbumIds(albums);
        if (albums is not null && albumIds.Count == 0)
        {
            return;
        }

        IsScanning = true;
        try
        {
            await (albums is null ? ScanLibraryAsync(cancellationToken) : ScanAlbumsAsync(albumIds, cancellationToken));
            await UpdateArtworkAsync(cancellationToken);
            StatusText = LibraryStatus.ReadingNames;
            if (await _catalog.ReadArtistNamesAsync(cancellationToken))
            {
                await ReloadAlbumsAsync();
            }

            StatusText = DescribeLibrary();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusText = LibraryStatus.ScanCancelled;
        }
        finally
        {
            IsScanning = false;
        }
    }

    private bool CanEditFolders() => IsInitialized && !IsScanning;

    [RelayCommand(CanExecute = nameof(CanEditFolders))]
    private async Task AddFolderAsync()
    {
        var picked = _folderPicker.PickFolders();
        if (picked.Count == 0)
        {
            return;
        }

        var folders = MusicFolders.Concat(picked).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        await SaveFoldersAsync(folders);
        await StartRescanAsync();
    }

    [RelayCommand(CanExecute = nameof(CanEditFolders))]
    private async Task RemoveFolderAsync(string folder)
    {
        var folders = MusicFolders.Where(existing => !string.Equals(existing, folder, StringComparison.OrdinalIgnoreCase)).ToList();
        await SaveFoldersAsync(folders);

        // Scanning with the folder gone removes its tracks.
        await StartRescanAsync();
    }

    private async Task SaveFoldersAsync(IReadOnlyList<string> folders)
    {
        await Task.Run(() => _settings.Update(settings => settings with { MusicFolders = folders }));
        MusicFolders = folders;
    }

    private Task ScanLibraryAsync(CancellationToken cancellationToken) =>
        ScanAsync((roots, progress) => _scanService.ScanAsync(roots, progress, cancellationToken), cancellationToken);

    private Task ScanAlbumsAsync(IReadOnlyList<long> albumIds, CancellationToken cancellationToken) =>
        ScanAsync((roots, progress) => _scanService.RescanAlbumsAsync(albumIds, roots, progress, cancellationToken), cancellationToken);

    private async Task ScanAsync(
        Func<IReadOnlyList<string>, IProgress<ScanProgress>, Task<ScanResult>> scan, CancellationToken cancellationToken)
    {
        StatusText = LibraryStatus.LookingForChanges;
        var roots = MusicFolders;
        var progress = new Progress<ScanProgress>(report => StatusText = LibraryStatus.DescribeProgress(LibraryStatus.ReadingTags, report));

        var result = await Task.Run(() => scan(roots, progress), cancellationToken);
        await ShowScannedTracksAsync(result);
    }

    private async Task ShowScannedTracksAsync(ScanResult result)
    {
        if (result.TracksUpdated > 0 || result.TracksRemoved > 0)
        {
            await ReloadAlbumsAsync();
            await Playlists.View.ReloadAfterScanAsync();
            _messenger.Send(new LibraryChangedMessage());
            await _session.RefreshTracksAsync();
        }
    }

    private async Task UpdateArtworkAsync(CancellationToken cancellationToken)
    {
        var progress = new Progress<ScanProgress>(report => StatusText = LibraryStatus.DescribeProgress(LibraryStatus.UpdatingArtwork, report));

        var processed = await Task.Run(() => _artworkService.UpdateThumbnails(progress, cancellationToken), cancellationToken);
        if (processed > 0)
        {
            _messenger.Send(new ArtworkUpdatedMessage());
            await ReloadAlbumsAsync();
        }
    }

    private async Task ReloadAlbumsAsync()
    {
        await _catalog.LoadAsync();

        // The artist may be gone, or have another name now. Not when only their formats are hidden.
        if (await ApplyFilterAsync() && Albums.Count == 0 && !await _catalog.HasArtistAsync(Pages.ShownArtist))
        {
            Pages.ShownArtist = "";
        }

        AlbumDetails.Refresh(_catalog.All);
    }

    // Returns whether the albums were replaced.
    private async Task<bool> ApplyFilterAsync()
    {
        var artists = Pages.RefreshArtistsAsync(SearchText);

        // Nothing is found when another search, artist or order was picked while this ran, and replaces it.
        var tiles = await _catalog.FindAsync(Pages.CreateFilter(SearchText));
        if (tiles is not null)
        {
            ReplaceAlbums(tiles);
        }

        await artists;
        return tiles is not null;
    }

    // A new list replaces every tile; the selection stays on the same album if it is still shown.
    private void ReplaceAlbums(IReadOnlyList<AlbumTileViewModel> tiles)
    {
        var selectedAlbumId = SelectedAlbum?.AlbumId;
        _isReplacingAlbums = true;
        try
        {
            Albums = tiles;
            Pages.HasPlayed = tiles.Any(tile => tile.IsPlayed);
            SelectedAlbum = selectedAlbumId is { } albumId ? tiles.FirstOrDefault(tile => tile.AlbumId == albumId) : null;
        }
        finally
        {
            _isReplacingAlbums = false;
        }

        if (IsInitialized && !IsScanning)
        {
            StatusText = DescribeLibrary();
        }
    }

    private string DescribeLibrary() => LibraryStatus.DescribeAlbums(Albums.Count, _catalog.All.Count, hasFolders: MusicFolders.Count > 0);

    [LoggerMessage(Level = LogLevel.Error, Message = "Filtering the album grid failed")]
    private partial void LogFilterFailed(Exception exception);
}
