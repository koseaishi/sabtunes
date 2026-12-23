using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Appearance;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The main window: library folders, scanning, the album grid with search and sort, and the session
/// restored at start.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private const string LoadingStatus = "Loading library…";
    private const string LookingForChangesStatus = "Looking for changes…";
    private const string NoFoldersStatus = "Add a music folder to get started";
    private const string ScanCancelledStatus = "Scan cancelled";
    private const string ReadingTagsActivity = "Reading tags";
    private const string UpdatingArtworkActivity = "Updating artwork";
    private const double VolumePercentScale = 100;

    private readonly LibraryScanService _scanService;
    private readonly ArtworkService _artworkService;
    private readonly ILibraryRepository _repository;
    private readonly IThumbnailStore _thumbnailStore;
    private readonly UserSettingsService _settings;
    private readonly PlaybackService _playback;
    private readonly IFolderPicker _folderPicker;
    private readonly IMessenger _messenger;
    private readonly ILogger<MainViewModel> _logger;

    // Every album in the library; Albums is this list filtered by the search and sorted.
    private IReadOnlyList<AlbumTileViewModel> _allAlbums = [];
    private AlbumSearchIndex _searchIndex = AlbumSearchIndex.Empty;
    private int _filterVersion;

    // Group headers come and go with the theme; without them every album is in one group, so rows stay full.
    private readonly ThemeService _themes;
    private bool _showGroups;

    // While the grid's list is replaced, the ListView clears its selection; that must not close the album panel.
    private bool _isReplacingAlbums;

    [ObservableProperty]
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
    private AlbumSortOption _selectedSort = AlbumSortOption.All[0];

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
        IThumbnailStore thumbnailStore,
        UserSettingsService settings,
        PlaybackService playback,
        IFolderPicker folderPicker,
        IMessenger messenger,
        PlayerViewModel player,
        AlbumDetailsViewModel albumDetails,
        NowPlayingViewModel nowPlaying,
        QueueViewModel queue,
        PanelLayoutViewModel layout,
        PlaylistsViewModel playlists,
        ThemeService themes,
        ILogger<MainViewModel> logger)
    {
        _themes = themes;
        _showGroups = themes.Current.GetToggle(ThemeKeys.GridShowGroups);

        // Both live as long as the app, so the subscription is never removed.
        _themes.ThemeChanged += OnThemeChanged;
        Player = player;
        AlbumDetails = albumDetails;
        NowPlaying = nowPlaying;
        Queue = queue;
        Layout = layout;
        Playlists = playlists;
        _scanService = scanService;
        _artworkService = artworkService;
        _repository = repository;
        _thumbnailStore = thumbnailStore;
        _settings = settings;
        _playback = playback;
        _folderPicker = folderPicker;
        _messenger = messenger;
        _logger = logger;

        _messenger.Register<MainViewModel, ShowAlbumMessage>(this, static (self, message) => self.ShowAlbum(message.AlbumKey));
        _messenger.Register<MainViewModel, CoverChosenMessage>(this, static (self, message) => _ = self.StartRescanAsync());
    }

    public PlayerViewModel Player { get; }

    public AlbumDetailsViewModel AlbumDetails { get; }

    public NowPlayingViewModel NowPlaying { get; }

    public QueueViewModel Queue { get; }

    public PanelLayoutViewModel Layout { get; }

    public PlaylistsViewModel Playlists { get; }

    /// <summary>Stops any running scan; called when the window closes.</summary>
    public void CancelBackgroundWork() => RescanCommand.Cancel();

    /// <summary>Saves the window placement, volume, sort order and queue for the next start.</summary>
    /// <param name="placement">Where the window is, or <see langword="null"/> to keep the saved placement.</param>
    public void SaveSession(WindowPlacement? placement)
    {
        try
        {
            if (!IsInitialized)
            {
                // Closed while still loading: the queue, volume and sort were never restored, so saving them
                // now would replace the last session with empty defaults.
                _settings.Update(settings => settings with { Window = placement ?? settings.Window });
                return;
            }

            var session = CaptureSession();
            _settings.Update(settings => settings with
            {
                Window = placement ?? settings.Window,
                Volume = Player.VolumePercent / VolumePercentScale,
                Session = session,
                AlbumSort = SelectedSort.Order.ToString(),
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSessionNotSaved(ex.Message);
        }
    }

    // A single click on an album opens it in the album panel.
    /// <summary>Gets or sets whether a selection box is being dragged over the grid (set by the view).</summary>
    public bool IsBoxSelecting { get; set; }

    // Selecting with a box (several albums at once) leaves the album panel as it is.
    partial void OnSelectedAlbumChanged(AlbumTileViewModel? value)
    {
        if (!_isReplacingAlbums && !IsBoxSelecting)
        {
            AlbumDetails.ShowCommand.Execute(value);
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        // Search looks through the library, so typing leaves an open playlist.
        if (value.Length > 0)
        {
            Playlists.ShowLibraryCommand.Execute(null);
        }

        AlbumDetails.SetSearch(value);
        RefilterAlbums();
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        var showGroups = _themes.Current.GetToggle(ThemeKeys.GridShowGroups);
        if (showGroups != _showGroups)
        {
            _showGroups = showGroups;
            RefilterAlbums();
        }
    }

    partial void OnSelectedSortChanged(AlbumSortOption value) => RefilterAlbums();

    // async void: called from property-change handlers. Errors are logged so typing never takes the app down.
    private async void RefilterAlbums()
    {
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
    private void CloseAlbum() => SelectedAlbum = null;

    // From the queue's "Show album". A search that hides the album is cleared; the refilter keeps the selection.
    private void ShowAlbum(string albumKey)
    {
        var tile = _allAlbums.FirstOrDefault(album => string.Equals(album.Album.Key, albumKey, StringComparison.Ordinal));
        if (tile is null)
        {
            return;
        }

        Playlists.ShowLibraryCommand.Execute(null);

        if (!Albums.Contains(tile))
        {
            SearchText = "";
        }

        SelectedAlbum = tile;
    }

    [RelayCommand]
    private void ClearSearch() => SearchText = "";

    [RelayCommand]
    private async Task InitializeAsync()
    {
        StatusText = LoadingStatus;
        var settings = await Task.Run(() =>
        {
            _repository.Initialize();
            return _settings.Current;
        });

        MusicFolders = settings.MusicFolders;
        Player.VolumePercent = Math.Clamp(settings.Volume, 0, 1) * VolumePercentScale;
        SelectedSort = AlbumSortOption.FromName(settings.AlbumSort);
        await ReloadAlbumsAsync();
        await Playlists.LoadAsync();
        await RestoreSessionAsync(settings.Session);
        IsInitialized = true;
        await StartRescanAsync();
    }

    // ExecuteAsync ignores CanExecute and cancels a running execution, so never call it while a scan runs.
    private Task StartRescanAsync() =>
        RescanCommand.IsRunning
            ? RescanCommand.ExecutionTask ?? Task.CompletedTask
            : RescanCommand.ExecuteAsync(null);

    [RelayCommand(IncludeCancelCommand = true, CanExecute = nameof(IsInitialized))]
    private async Task RescanAsync(CancellationToken cancellationToken)
    {
        IsScanning = true;
        try
        {
            await ScanLibraryAsync(cancellationToken);
            await UpdateArtworkAsync(cancellationToken);
            StatusText = DescribeLibrary();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusText = ScanCancelledStatus;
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
        var folders = MusicFolders
            .Where(existing => !string.Equals(existing, folder, StringComparison.OrdinalIgnoreCase))
            .ToList();
        await SaveFoldersAsync(folders);

        // Scanning with the folder gone removes its tracks.
        await StartRescanAsync();
    }

    private async Task SaveFoldersAsync(IReadOnlyList<string> folders)
    {
        await Task.Run(() => _settings.Update(settings => settings with { MusicFolders = folders }));
        MusicFolders = folders;
    }

    private async Task ScanLibraryAsync(CancellationToken cancellationToken)
    {
        StatusText = LookingForChangesStatus;
        var roots = MusicFolders;
        var progress = new Progress<ScanProgress>(report => StatusText = FormatProgress(ReadingTagsActivity, report));

        var result = await Task.Run(() => _scanService.ScanAsync(roots, progress, cancellationToken), cancellationToken);
        if (result.TracksUpdated > 0 || result.TracksRemoved > 0)
        {
            await ReloadAlbumsAsync();
        }
    }

    private async Task UpdateArtworkAsync(CancellationToken cancellationToken)
    {
        var progress = new Progress<ScanProgress>(report => StatusText = FormatProgress(UpdatingArtworkActivity, report));

        var processed = await Task.Run(() => _artworkService.UpdateThumbnails(progress, cancellationToken), cancellationToken);
        if (processed > 0)
        {
            _messenger.Send(new ArtworkUpdatedMessage());
            await ReloadAlbumsAsync();
        }
    }

    private async Task ReloadAlbumsAsync()
    {
        var stopwatch = Stopwatch.StartNew();
        (_allAlbums, _searchIndex) = await Task.Run(() =>
        {
            var albums = _repository.GetAlbums();
            var tiles = albums.Select(album => new AlbumTileViewModel(album, _thumbnailStore.GetThumbnailPath(album.Key))).ToList();
            return ((IReadOnlyList<AlbumTileViewModel>)tiles, AlbumSearchIndex.Build(albums, _repository.GetAlbumTrackText()));
        });

        await ApplyFilterAsync();
        LogAlbumsLoaded(_allAlbums.Count, stopwatch.ElapsedMilliseconds);
    }

    private async Task ApplyFilterAsync()
    {
        var version = ++_filterVersion;
        var all = _allAlbums;
        var index = _searchIndex;
        var search = SearchText;
        var order = SelectedSort.Order;
        var showGroups = _showGroups;
        var now = DateTime.Now;
        var (tiles, groups) = await Task.Run(() =>
        {
            var sorted = AlbumQuery.Apply(all, tile => tile.Album, search, order, index);
            var names = sorted.Select(tile => showGroups ? AlbumGroups.Of(tile.Album, order, now) : "").ToArray();
            return (sorted, names);
        });
        if (version != _filterVersion)
        {
            // Typing moved on while this ran; the newer filter replaces it.
            return;
        }

        // Tiles are shared between lists, so group names are only written for the list actually shown.
        for (var i = 0; i < tiles.Count; i++)
        {
            tiles[i].GroupName = groups[i];
        }

        // A new list replaces every tile; keep the selection on the same album if it is still shown.
        var selectedAlbumId = SelectedAlbum?.AlbumId;
        _isReplacingAlbums = true;
        try
        {
            Albums = tiles;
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

    private async Task RestoreSessionAsync(PlaybackSession? session)
    {
        if (session is null || session.QueuePaths.Count == 0)
        {
            return;
        }

        var found = await Task.Run(() => _repository.GetTracksByPath(session.QueuePaths));
        var byPath = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in found)
        {
            byPath.TryAdd(track.Path, track);
        }

        // Rebuild the queue in its saved order, dropping files no longer in the library.
        var tracks = new List<Track>(session.QueuePaths.Count);
        var currentIndex = -1;
        for (var i = 0; i < session.QueuePaths.Count; i++)
        {
            if (!byPath.TryGetValue(session.QueuePaths[i], out var track))
            {
                continue;
            }

            if (i == session.CurrentIndex)
            {
                currentIndex = tracks.Count;
            }

            tracks.Add(track);
        }

        var position = currentIndex >= 0 ? TimeSpan.FromSeconds(session.PositionSeconds) : TimeSpan.Zero;
        _playback.Restore(tracks, Math.Max(currentIndex, 0), position);
    }

    private PlaybackSession? CaptureSession()
    {
        var queue = _playback.Queue;
        if (queue.Count == 0)
        {
            return null;
        }

        var paths = queue.Select(item => item.Track.Path).ToList();
        var currentIndex = _playback.CurrentItem is { } current ? Math.Max(0, IndexOf(queue, current)) : 0;
        return new PlaybackSession(paths, currentIndex, _playback.Position.TotalSeconds);
    }

    private static int IndexOf(IReadOnlyList<QueueItem> queue, QueueItem item)
    {
        for (var i = 0; i < queue.Count; i++)
        {
            if (queue[i] == item)
            {
                return i;
            }
        }

        return -1;
    }

    private string DescribeLibrary()
    {
        if (MusicFolders.Count == 0 && _allAlbums.Count == 0)
        {
            return NoFoldersStatus;
        }

        return Albums.Count == _allAlbums.Count
            ? string.Create(CultureInfo.CurrentCulture, $"{_allAlbums.Count:N0} albums")
            : string.Create(CultureInfo.CurrentCulture, $"{Albums.Count:N0} of {_allAlbums.Count:N0} albums");
    }

    private static string FormatProgress(string activity, ScanProgress report) =>
        string.Create(CultureInfo.CurrentCulture, $"{activity}… {report.Processed:N0} of {report.Total:N0}");

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded {AlbumCount} albums in {ElapsedMs} ms")]
    private partial void LogAlbumsLoaded(int albumCount, long elapsedMs);

    [LoggerMessage(Level = LogLevel.Error, Message = "Filtering the album grid failed")]
    private partial void LogFilterFailed(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save the session: {Reason}")]
    private partial void LogSessionNotSaved(string reason);
}
