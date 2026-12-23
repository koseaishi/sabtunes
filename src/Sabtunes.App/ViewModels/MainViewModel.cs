using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The main window: library folders, scanning and the album grid.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private const string LoadingStatus = "Loading library…";
    private const string LookingForChangesStatus = "Looking for changes…";
    private const string NoFoldersStatus = "Add a music folder to get started";
    private const string ScanCancelledStatus = "Scan cancelled";
    private const string ReadingTagsActivity = "Reading tags";
    private const string UpdatingArtworkActivity = "Updating artwork";

    private readonly LibraryScanService _scanService;
    private readonly ArtworkService _artworkService;
    private readonly ILibraryRepository _repository;
    private readonly IThumbnailStore _thumbnailStore;
    private readonly IUserSettingsStore _settingsStore;
    private readonly IFolderPicker _folderPicker;
    private readonly IMessenger _messenger;
    private readonly ILogger<MainViewModel> _logger;

    [ObservableProperty]
    private IReadOnlyList<AlbumTileViewModel> _albums = [];

    [ObservableProperty]
    private AlbumTileViewModel? _selectedAlbum;

    [ObservableProperty]
    private IReadOnlyList<string> _musicFolders = [];

    [ObservableProperty]
    private string _statusText = "";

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
        IUserSettingsStore settingsStore,
        IFolderPicker folderPicker,
        IMessenger messenger,
        PlayerViewModel player,
        AlbumDetailsViewModel albumDetails,
        NowPlayingViewModel nowPlaying,
        QueueViewModel queue,
        ILogger<MainViewModel> logger)
    {
        Player = player;
        AlbumDetails = albumDetails;
        NowPlaying = nowPlaying;
        Queue = queue;
        _scanService = scanService;
        _artworkService = artworkService;
        _repository = repository;
        _thumbnailStore = thumbnailStore;
        _settingsStore = settingsStore;
        _folderPicker = folderPicker;
        _messenger = messenger;
        _logger = logger;
    }

    public PlayerViewModel Player { get; }

    public AlbumDetailsViewModel AlbumDetails { get; }

    public NowPlayingViewModel NowPlaying { get; }

    public QueueViewModel Queue { get; }

    /// <summary>Stops any running scan; called when the window closes.</summary>
    public void CancelBackgroundWork() => RescanCommand.Cancel();

    // A single click on an album opens it in the album panel.
    partial void OnSelectedAlbumChanged(AlbumTileViewModel? value) => AlbumDetails.ShowCommand.Execute(value);

    [RelayCommand]
    private void CloseAlbum() => SelectedAlbum = null;

    [RelayCommand]
    private async Task InitializeAsync()
    {
        StatusText = LoadingStatus;
        var settings = await Task.Run(() =>
        {
            _repository.Initialize();
            return _settingsStore.Load();
        });

        MusicFolders = settings.MusicFolders;
        await ReloadAlbumsAsync();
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
        var settings = new UserSettings { MusicFolders = folders };
        await Task.Run(() => _settingsStore.Save(settings));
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
        var tiles = await Task.Run(() => _repository.GetAlbums()
            .Select(album => new AlbumTileViewModel(album, _thumbnailStore.GetThumbnailPath(album.Key)))
            .ToList());

        // A reload replaces every tile; keep the user's selection on the same album.
        var selectedAlbumId = SelectedAlbum?.AlbumId;
        Albums = tiles;
        SelectedAlbum = selectedAlbumId is { } albumId ? tiles.Find(tile => tile.AlbumId == albumId) : null;
        LogAlbumsLoaded(tiles.Count, stopwatch.ElapsedMilliseconds);
    }

    private string DescribeLibrary() =>
        MusicFolders.Count == 0 && Albums.Count == 0
            ? NoFoldersStatus
            : string.Create(CultureInfo.CurrentCulture, $"{Albums.Count:N0} albums");

    private static string FormatProgress(string activity, ScanProgress report) =>
        string.Create(CultureInfo.CurrentCulture, $"{activity}… {report.Processed:N0} of {report.Total:N0}");

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded {AlbumCount} albums in {ElapsedMs} ms")]
    private partial void LogAlbumsLoaded(int albumCount, long elapsedMs);
}
