using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Messages;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The now-playing bar: current track, transport, seek and volume, plus "play this album" actions.
/// </summary>
/// <remarks>Create on the UI thread: the position refresh loop resumes on the creating context.</remarks>
public sealed partial class PlayerViewModel : ObservableObject, IDisposable
{
    private const string NothingPlayingTitle = "Nothing playing";
    private const double MaxVolumePercent = 100;

    // Smooth enough for a seek bar and clock, cheap enough to ignore.
    private static readonly TimeSpan PositionRefreshInterval = TimeSpan.FromMilliseconds(200);

    private readonly PlaybackService _playback;
    private readonly ILibraryRepository _repository;
    private readonly IThumbnailStore _thumbnailStore;
    private readonly IShell _shell;
    private readonly CoverChoiceService _covers;
    private readonly ICoverFilePicker _coverPicker;
    private readonly IMessenger _messenger;
    private readonly ILogger<PlayerViewModel> _logger;
    private readonly PeriodicTimer _refreshTimer = new(PositionRefreshInterval);
    private readonly Task _refreshLoop;

    private bool _isSeeking;
    private QueueItem? _seekItem;

    [ObservableProperty]
    private string _title = NothingPlayingTitle;

    [ObservableProperty]
    private string _subtitle = "";

    [ObservableProperty]
    private ThumbnailReference? _artwork;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private double _positionSeconds;

    [ObservableProperty]
    private double _durationSeconds;

    [ObservableProperty]
    private string _positionText = TimeFormat.Format(TimeSpan.Zero);

    [ObservableProperty]
    private string _durationText = TimeFormat.Format(TimeSpan.Zero);

    [ObservableProperty]
    private double _volumePercent = MaxVolumePercent;

    public PlayerViewModel(
        PlaybackService playback,
        ILibraryRepository repository,
        IThumbnailStore thumbnailStore,
        IShell shell,
        CoverChoiceService covers,
        ICoverFilePicker coverPicker,
        IMessenger messenger,
        ILogger<PlayerViewModel> logger)
    {
        _covers = covers;
        _coverPicker = coverPicker;
        _messenger = messenger;
        _playback = playback;
        _repository = repository;
        _thumbnailStore = thumbnailStore;
        _shell = shell;
        _logger = logger;

        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _playback.StateChanged += OnStateChanged;
        _refreshLoop = RefreshPositionLoopAsync();
    }

    /// <summary>Called by the view when the user presses on the seek bar.</summary>
    public void BeginSeek()
    {
        _isSeeking = true;
        _seekItem = _playback.CurrentItem;
    }

    /// <summary>Called by the view when the user releases the seek bar; seeks to where the bar now is.</summary>
    public void CommitSeek()
    {
        if (!_isSeeking)
        {
            return;
        }

        _isSeeking = false;

        // The track changed during the drag: the bar's position belongs to the old track.
        if (_seekItem is not null && _seekItem == _playback.CurrentItem)
        {
            _playback.Seek(TimeSpan.FromSeconds(PositionSeconds));
        }

        _seekItem = null;
        RefreshPosition();
    }

    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _playback.StateChanged -= OnStateChanged;

        // Ends the refresh loop: WaitForNextTickAsync returns false once the timer is disposed.
        _refreshTimer.Dispose();
    }

    [RelayCommand]
    private Task PlayPauseAsync() => _playback.TogglePauseAsync();

    [RelayCommand]
    private Task NextAsync() => _playback.NextAsync();

    [RelayCommand]
    private Task PreviousAsync() => _playback.PreviousAsync();

    [RelayCommand]
    private async Task PlayAlbumAsync(object? albums)
    {
        var tracks = await LoadAlbumTracksAsync(albums);
        if (tracks.Count > 0)
        {
            await _playback.PlayAsync(tracks, 0);
        }
    }

    [RelayCommand]
    private async Task PlayAlbumNextAsync(object? albums) =>
        await _playback.PlayNextAsync(await LoadAlbumTracksAsync(albums));

    [RelayCommand]
    private async Task QueueAlbumAsync(object? albums) =>
        await _playback.EnqueueAsync(await LoadAlbumTracksAsync(albums));

    [RelayCommand]
    private async Task ShuffleAlbumAsync(object? albums)
    {
        var tracks = (await LoadAlbumTracksAsync(albums)).ToArray();
        Random.Shared.Shuffle(tracks);
        if (tracks.Length > 0)
        {
            await _playback.PlayAsync(tracks, 0);
        }
    }

    [RelayCommand]
    private async Task OpenAlbumFolderAsync(object? albums)
    {
        if ((await LoadAlbumTracksAsync(albums)) is [var first, ..])
        {
            _shell.ShowInFolder(first.Path);
        }
    }

    // For when no cover was found: the picker opens in the album's folder.
    [RelayCommand]
    private async Task ChooseCoverAsync(object? albums)
    {
        var ids = AlbumIds(albums);
        if (ids.Count == 0)
        {
            return;
        }

        var tracks = await Task.Run(() => _repository.GetAlbumTracks(ids[0]));
        var startFolder = tracks.Count > 0 ? Path.GetDirectoryName(tracks[0].Path) : null;
        if (_coverPicker.PickImage(startFolder) is { } image)
        {
            await _covers.ChooseAsync(ids, image);
            _messenger.Send(new CoverChosenMessage());
        }
    }

    [RelayCommand]
    private async Task UseAutomaticCoverAsync(object? albums)
    {
        var ids = AlbumIds(albums);
        if (ids.Count > 0)
        {
            await _covers.UseAutomaticAsync(ids);
            _messenger.Send(new CoverChosenMessage());
        }
    }

    // The album commands take one tile (double-click) or the grid's selected tiles (menu, keys).
    private static List<long> AlbumIds(object? albums) => albums switch
    {
        AlbumTileViewModel album => [album.AlbumId],
        System.Collections.IEnumerable items => items.OfType<AlbumTileViewModel>().Select(album => album.AlbumId).ToList(),
        _ => [],
    };

    private async Task<IReadOnlyList<Track>> LoadAlbumTracksAsync(object? albums)
    {
        var ids = AlbumIds(albums);
        return ids.Count == 0 ? [] : await Task.Run(() => ids.SelectMany(_repository.GetAlbumTracks).ToList());
    }

    partial void OnPositionSecondsChanged(double value) => PositionText = TimeFormat.FormatSeconds(value);

    partial void OnVolumePercentChanged(double value) => _playback.Volume = value / MaxVolumePercent;

    private void OnCurrentTrackChanged(object? sender, EventArgs e)
    {
        var track = _playback.CurrentTrack;
        if (track is null)
        {
            Title = NothingPlayingTitle;
            Subtitle = "";
            Artwork = null;
            return;
        }

        Title = track.Title;
        Subtitle = track.Album.Length > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{track.Artist} — {track.Album}")
            : track.Artist;
        Artwork = new ThumbnailReference(_thumbnailStore.GetThumbnailPath(track.AlbumKey));
        RefreshPosition();
    }

    private void OnStateChanged(object? sender, EventArgs e) => RefreshPosition();

    private void RefreshPosition()
    {
        IsPlaying = _playback.State == PlayerState.Playing;
        if (_isSeeking)
        {
            return;
        }

        DurationSeconds = _playback.Duration.TotalSeconds;
        DurationText = TimeFormat.Format(_playback.Duration);
        PositionSeconds = _playback.Position.TotalSeconds;
    }

    private async Task RefreshPositionLoopAsync()
    {
        try
        {
            while (await _refreshTimer.WaitForNextTickAsync())
            {
                RefreshPosition();
            }
        }
        catch (Exception ex)
        {
            // Owner of this background loop: log and stop updating rather than crash the app.
            LogRefreshFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Now-playing position updates stopped")]
    private partial void LogRefreshFailed(Exception exception);
}
