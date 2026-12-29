using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// With <see cref="Preferences.SavesStorage"/>, keeps only the sound graphs of the song that plays and the next one.
/// </summary>
/// <remarks>Create on the UI thread, which <see cref="PlaybackService"/> belongs to.</remarks>
public sealed partial class LowStorageService : IDisposable
{
    private readonly PlaybackService _playback;
    private readonly PreferencesService _preferences;
    private readonly ISoundGraphStore _store;
    private readonly ILogger<LowStorageService> _logger;

    // Held while deleting, so that an earlier round cannot take away what a later one keeps.
    private readonly object _deleting = new();

    // The songs whose graphs stay. Replaced, never changed.
    private volatile string[]? _kept;

    /// <summary>Initializes a new instance of the <see cref="LowStorageService"/> class.</summary>
    /// <param name="playback">Knows what plays now and next.</param>
    /// <param name="preferences">Tell whether to save storage.</param>
    /// <param name="store">Keeps the graphs.</param>
    /// <param name="logger">The logger.</param>
    public LowStorageService(
        PlaybackService playback, PreferencesService preferences, ISoundGraphStore store, ILogger<LowStorageService> logger)
    {
        _playback = playback;
        _preferences = preferences;
        _store = store;
        _logger = logger;
        _playback.CurrentTrackChanged += OnChanged;
        _playback.QueueChanged += OnChanged;
        _playback.RepeatChanged += OnChanged;
        _preferences.Changed += OnChanged;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _playback.CurrentTrackChanged -= OnChanged;
        _playback.QueueChanged -= OnChanged;
        _playback.RepeatChanged -= OnChanged;
        _preferences.Changed -= OnChanged;
    }

    // async void: event handler. What could not be deleted is tried again with the next song.
    private async void OnChanged(object? sender, EventArgs e)
    {
        try
        {
            if (!_preferences.Current.SavesStorage)
            {
                _kept = null;
                return;
            }

            var kept = new[] { _playback.CurrentTrack?.Path, _playback.NextTrack?.Path }.OfType<string>().ToArray();

            // Nothing plays yet while the app starts. The graphs of the last session's songs are needed in a moment.
            if (kept.Length == 0 || (_kept is { } before && before.SequenceEqual(kept)))
            {
                return;
            }

            _kept = kept;
            await Task.Run(DeleteOthers).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogFailed(ex);
        }
    }

    private void DeleteOthers()
    {
        lock (_deleting)
        {
            if (_kept is { } kept)
            {
                _store.DeleteOthers(kept);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not delete the sound graphs that are not needed")]
    private partial void LogFailed(Exception exception);
}
