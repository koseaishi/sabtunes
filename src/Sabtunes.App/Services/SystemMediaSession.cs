using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Artwork;
using Sabtunes.Core.Application.Playback;
using Windows.Media;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Sabtunes.App.Services;

/// <summary>
/// Connects playback to Windows: the media keys (also when Sabtunes is in the background) and the media
/// overlay with title, artist and cover.
/// </summary>
public sealed partial class SystemMediaSession : IDisposable
{
    private readonly PlaybackService _playback;
    private readonly IThumbnailStore _thumbnailStore;
    private readonly ILogger<SystemMediaSession> _logger;
    private SystemMediaTransportControls? _controls;
    private Dispatcher? _dispatcher;
    private int _displayVersion;

    public SystemMediaSession(PlaybackService playback, IThumbnailStore thumbnailStore, ILogger<SystemMediaSession> logger)
    {
        _playback = playback;
        _thumbnailStore = thumbnailStore;
        _logger = logger;
    }

    /// <summary>Gets whether Windows accepted the session; when false, media keys work only while focused.</summary>
    public bool IsConnected => _controls is not null;

    /// <summary>Registers the window with Windows. Call once its handle exists (after SourceInitialized).</summary>
    /// <param name="window">The main window.</param>
    public void Attach(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        _dispatcher = window.Dispatcher;
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            _controls = SystemMediaTransportControlsInterop.GetForWindow(handle);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            LogUnavailable(ex.Message);
            return;
        }

        _controls.IsEnabled = true;
        _controls.IsPlayEnabled = true;
        _controls.IsPauseEnabled = true;
        _controls.IsNextEnabled = true;
        _controls.IsPreviousEnabled = true;
        _controls.ButtonPressed += OnButtonPressed;
        _controls.DisplayUpdater.Type = MediaPlaybackType.Music;

        _playback.CurrentTrackChanged += OnCurrentTrackChanged;
        _playback.TrackDetailsChanged += OnCurrentTrackChanged;
        _playback.StateChanged += OnStateChanged;
        OnCurrentTrackChanged(this, EventArgs.Empty);
        OnStateChanged(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnCurrentTrackChanged;
        _playback.TrackDetailsChanged -= OnCurrentTrackChanged;
        _playback.StateChanged -= OnStateChanged;
        if (_controls is not null)
        {
            _controls.ButtonPressed -= OnButtonPressed;
            _controls.IsEnabled = false;
            _controls = null;
        }
    }

    // Raised on a Windows thread; playback is UI-thread-only.
    private void OnButtonPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
    {
        var button = args.Button;
        _dispatcher?.InvokeAsync(async () =>
        {
            try
            {
                await PressAsync(button);
            }
            catch (Exception ex)
            {
                LogButtonFailed(button.ToString(), ex);
            }
        });
    }

    private Task PressAsync(SystemMediaTransportControlsButton button)
    {
        var isPlaying = _playback.State == PlayerState.Playing;
        return button switch
        {
            SystemMediaTransportControlsButton.Play when !isPlaying => _playback.TogglePauseAsync(),
            SystemMediaTransportControlsButton.Pause when isPlaying => _playback.TogglePauseAsync(),
            SystemMediaTransportControlsButton.Next => _playback.NextAsync(),
            SystemMediaTransportControlsButton.Previous => _playback.PreviousAsync(),
            _ => Task.CompletedTask,
        };
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_controls is null)
        {
            return;
        }

        _controls.PlaybackStatus = _playback.State switch
        {
            PlayerState.Playing => MediaPlaybackStatus.Playing,
            PlayerState.Paused => MediaPlaybackStatus.Paused,
            _ => _playback.CurrentTrack is null ? MediaPlaybackStatus.Closed : MediaPlaybackStatus.Stopped,
        };
    }

    // async void: event handler. Errors are logged; the overlay is a nicety and must never break playback.
    private async void OnCurrentTrackChanged(object? sender, EventArgs e)
    {
        if (_controls is null)
        {
            return;
        }

        var version = ++_displayVersion;
        var updater = _controls.DisplayUpdater;
        var track = _playback.CurrentTrack;
        try
        {
            if (track is null)
            {
                updater.ClearAll();
                updater.Type = MediaPlaybackType.Music;
                updater.Update();
                return;
            }

            updater.MusicProperties.Title = track.Title;
            updater.MusicProperties.Artist = track.Artist;
            updater.MusicProperties.AlbumArtist = track.AlbumArtist;
            updater.MusicProperties.AlbumTitle = track.Album;
            updater.MusicProperties.TrackNumber = (uint)Math.Max(0, track.TrackNumber);
            updater.Thumbnail = null;
            updater.Update();

            var thumbnail = await LoadThumbnailAsync(_thumbnailStore.GetThumbnailPath(track.AlbumKey));
            if (version == _displayVersion && thumbnail is not null)
            {
                updater.Thumbnail = thumbnail;
                updater.Update();
            }
        }
        catch (Exception ex)
        {
            LogDisplayFailed(ex);
        }
    }

    private static async Task<RandomAccessStreamReference?> LoadThumbnailAsync(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var file = await StorageFile.GetFileFromPathAsync(path);
        return RandomAccessStreamReference.CreateFromFile(file);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Windows media controls are unavailable: {Reason}")]
    private partial void LogUnavailable(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Media button {Button} failed")]
    private partial void LogButtonFailed(string button, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Updating the Windows media overlay failed")]
    private partial void LogDisplayFailed(Exception exception);
}
