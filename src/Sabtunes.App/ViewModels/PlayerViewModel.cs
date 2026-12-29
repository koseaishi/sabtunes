using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Sabtunes.App.Services;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Domain;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// The player bar: transport, seek, volume, shuffle and repeat, plus "play this album" actions.
/// </summary>
/// <remarks>Create on the UI thread: the position refresh loop resumes on the creating context.</remarks>
public sealed partial class PlayerViewModel : ObservableObject, IDisposable
{
    private const double MaxVolumePercent = 100;

    // For unmuting when the volume was dragged to nothing: loud enough to hear, not enough to startle.
    private const double QuietVolumePercent = 30;

    // The most that is left when the volume set in Windows stops holding the sound back.
    private const double CarefulVolumePercent = 20;

    // Smooth enough for a seek bar and clock, cheap enough to ignore.
    private static readonly TimeSpan PositionRefreshInterval = TimeSpan.FromMilliseconds(200);

    // Skipping ahead stops here, so the song ends by itself and the next one follows as usual.
    private static readonly TimeSpan SeekEndMargin = TimeSpan.FromSeconds(1);

    private readonly PlaybackService _playback;
    private readonly SoundOutputService _output;
    private readonly ILibraryRepository _repository;
    private readonly IShell _shell;
    private readonly ILogger<PlayerViewModel> _logger;
    private readonly PeriodicTimer _refreshTimer = new(PositionRefreshInterval);
    private readonly Task _refreshLoop;

    private double? _volumeBeforeMute;
    private QueueItem? _seekItem;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private double _positionSeconds;

    // Held on the seek bar or in the audio picture. The position is then where it is held, not where the song is.
    [ObservableProperty]
    private bool _isSeeking;

    [ObservableProperty]
    private double _durationSeconds;

    [ObservableProperty]
    private string _positionText = TimeFormat.Format(TimeSpan.Zero);

    [ObservableProperty]
    private string _durationText = TimeFormat.Format(TimeSpan.Zero);

    [ObservableProperty]
    private double _volumePercent = MaxVolumePercent;

    // Off while the samples are to reach the device untouched; muting still works then.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VolumeHint))]
    private bool _canChangeVolume = true;

    // Why there is no sound; empty while all is well.
    [ObservableProperty]
    private string _outputNotice = "";

    [ObservableProperty]
    private bool _isShuffled;

    [ObservableProperty]
    private RepeatMode _repeat;

    public PlayerViewModel(
        PlaybackService playback,
        SoundOutputService output,
        ILibraryRepository repository,
        IShell shell,
        SoundViewModel sound,
        ILogger<PlayerViewModel> logger)
    {
        _playback = playback;
        _output = output;
        _repository = repository;
        _shell = shell;
        _logger = logger;
        Sound = sound;
        ReadLevel = playback.GetLevel;
        ReadPosition = () => IsSeeking ? TimeSpan.FromSeconds(PositionSeconds) : playback.Position;

        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _playback.StateChanged += OnStateChanged;
        _playback.QueueChanged += OnQueueChanged;
        _output.Changed += OnOutputChanged;
        _output.LoudnessRisked += OnLoudnessRisked;
        _refreshLoop = RefreshPositionLoopAsync();
    }

    /// <summary>Gets how to read the loudness right now. Pulled by the meter each frame instead of pushed as changes.</summary>
    public Func<StereoLevel> ReadLevel { get; }

    /// <summary>Gets how to read the position right now, for what moves too smoothly for <see cref="PositionSeconds"/>.</summary>
    public Func<TimeSpan> ReadPosition { get; }

    public string VolumeHint =>
        CanChangeVolume ? Phrase.Of("Volume") : Phrase.Of("Always full, for untouched sound. You can change that in the settings.");

    /// <summary>Gets the pictures of the current song's sound.</summary>
    public SoundViewModel Sound { get; }

    /// <summary>Puts back the volume, shuffle and repeat from the last session. Call it before restoring the queue.</summary>
    /// <param name="settings">The saved settings.</param>
    /// <returns>A task that completes once they apply.</returns>
    public async Task RestoreAsync(UserSettings settings)
    {
        VolumePercent = Math.Clamp(settings.Volume, 0, 1) * MaxVolumePercent;
        await _output.RestoreAsync(settings.Sound);
        Repeat = settings.Repeat;
        await _playback.SetRepeatAsync(Repeat);
        if (settings.IsShuffled)
        {
            IsShuffled = true;
            await _playback.ShuffleAsync();
        }
    }

    /// <summary>Adds the volume, shuffle and repeat as they are now to the settings.</summary>
    /// <param name="settings">The settings to change.</param>
    /// <returns>The changed settings.</returns>
    public UserSettings Capture(UserSettings settings) => settings with
    {
        Volume = (_volumeBeforeMute ?? VolumePercent) / MaxVolumePercent,
        IsShuffled = IsShuffled,
        Repeat = Repeat,
    };

    /// <summary>Turns the volume up (positive) or down. When muted, it continues from the volume before that.</summary>
    /// <param name="percent">How much.</param>
    public void ChangeVolume(double percent)
    {
        if (!CanChangeVolume)
        {
            return;
        }

        var volume = Math.Clamp((_volumeBeforeMute ?? VolumePercent) + percent, 0, MaxVolumePercent);
        _volumeBeforeMute = null;
        VolumePercent = volume;
    }

    /// <summary>Silences the music, or brings back the volume from before.</summary>
    public void ToggleMute()
    {
        if (VolumePercent > 0)
        {
            var volume = VolumePercent;
            VolumePercent = 0;
            _volumeBeforeMute = volume;
        }
        else
        {
            VolumePercent = _volumeBeforeMute ?? QuietVolumePercent;
        }
    }

    /// <summary>Jumps ahead (positive) or back within the song. Ignored while the position is held.</summary>
    /// <param name="offset">How far.</param>
    public void SeekBy(TimeSpan offset)
    {
        var duration = _playback.Duration;
        if (IsSeeking || duration <= TimeSpan.Zero)
        {
            return;
        }

        var latest = Math.Max(0, (duration - SeekEndMargin).TotalSeconds);
        if (offset > TimeSpan.Zero && _playback.Position.TotalSeconds >= latest)
        {
            return;
        }

        _playback.Seek(TimeSpan.FromSeconds(Math.Clamp((_playback.Position + offset).TotalSeconds, 0, latest)));
        RefreshPosition();
    }

    /// <summary>Called by the view when the user presses on the seek bar or the audio picture.</summary>
    public void BeginSeek()
    {
        IsSeeking = true;
        _seekItem = _playback.CurrentItem;
    }

    /// <summary>Called by the view when the user lets go; seeks to where the position now is.</summary>
    public void CommitSeek()
    {
        if (!IsSeeking)
        {
            return;
        }

        IsSeeking = false;

        // The track changed during the drag: the position held belongs to the old track.
        if (_seekItem is not null && _seekItem == _playback.CurrentItem)
        {
            _playback.Seek(TimeSpan.FromSeconds(PositionSeconds));
        }

        _seekItem = null;
        RefreshPosition();
    }

    /// <summary>Called by the view when the drag was interrupted; goes back to where the song is.</summary>
    public void CancelSeek()
    {
        IsSeeking = false;
        _seekItem = null;
        RefreshPosition();
    }

    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _playback.StateChanged -= OnStateChanged;
        _playback.QueueChanged -= OnQueueChanged;
        _output.Changed -= OnOutputChanged;
        _output.LoudnessRisked -= OnLoudnessRisked;

        // Ends the refresh loop: WaitForNextTickAsync returns false once the timer is disposed.
        _refreshTimer.Dispose();
    }

    [RelayCommand]
    private Task PlayPauseAsync() => _playback.TogglePauseAsync();

    [RelayCommand]
    private Task NextAsync() => _playback.NextAsync();

    [RelayCommand]
    private Task PreviousAsync() => _playback.PreviousAsync();

    // Concurrent: the next file may take a while to open, and the button must not go dead meanwhile.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ToggleShuffleAsync()
    {
        IsShuffled = !IsShuffled;
        return IsShuffled ? _playback.ShuffleAsync() : _playback.UnshuffleAsync();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CycleRepeatAsync() => ChangeRepeatAsync(Repeat switch
    {
        RepeatMode.Off => RepeatMode.All,
        RepeatMode.All => RepeatMode.One,
        _ => RepeatMode.Off,
    });

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CycleRepeatBackAsync() => ChangeRepeatAsync(Repeat switch
    {
        RepeatMode.Off => RepeatMode.One,
        RepeatMode.One => RepeatMode.All,
        _ => RepeatMode.Off,
    });

    private Task ChangeRepeatAsync(RepeatMode mode)
    {
        Repeat = mode;
        return _playback.SetRepeatAsync(mode);
    }

    [RelayCommand]
    private async Task PlayAlbumAsync(object? albums) =>
        await _playback.PlayAllAsync(await LoadAlbumTracksAsync(albums));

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

    private async Task<IReadOnlyList<Track>> LoadAlbumTracksAsync(object? albums)
    {
        var ids = Selection.AlbumIds(albums);
        return ids.Count == 0 ? [] : await Task.Run(() => ids.SelectMany(_repository.GetAlbumTracks).ToList());
    }

    partial void OnPositionSecondsChanged(double value) => PositionText = TimeFormat.FormatSeconds(value);

    partial void OnVolumePercentChanged(double value)
    {
        _volumeBeforeMute = null;
        _playback.Volume.Level = value / MaxVolumePercent;
    }

    private void OnCurrentTrackChanged(object? sender, EventArgs e) => RefreshPosition();

    private void OnStateChanged(object? sender, EventArgs e) => RefreshPosition();

    private void OnOutputChanged(object? sender, EventArgs e) => CanChangeVolume = !_output.Current.IsUntouched;

    // What was set while muted counts as well: unmuting must not be loud either.
    private void OnLoudnessRisked(object? sender, EventArgs e)
    {
        if (_volumeBeforeMute is { } volume)
        {
            _volumeBeforeMute = Math.Min(volume, CarefulVolumePercent);
        }

        VolumePercent = Math.Min(VolumePercent, CarefulVolumePercent);
    }

    // A playlist's shuffle button changes it too.
    private void OnQueueChanged(object? sender, EventArgs e) => IsShuffled = _playback.IsShuffled;

    private void RefreshPosition()
    {
        // While a device opens nothing plays for a moment. The button and the position must not flicker for that.
        IsPlaying = _playback.State == PlayerState.Playing || _playback.IsStarting;
        OutputNotice = SignalText.Describe(_playback.OutputProblem);
        if (IsSeeking || (_playback.IsStarting && _playback.State == PlayerState.Stopped))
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
