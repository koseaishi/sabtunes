using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Settings;

namespace Sabtunes.App.ViewModels;

/// <summary>
/// Saves what the next start brings back, when the window closes.
/// </summary>
public sealed partial class SessionSaver
{
    private readonly UserSettingsService _settings;
    private readonly PlaybackSessionService _session;
    private readonly PlayerViewModel _player;
    private readonly LibraryPagesViewModel _pages;
    private readonly ILogger<SessionSaver> _logger;

    public SessionSaver(
        UserSettingsService settings,
        PlaybackSessionService session,
        PlayerViewModel player,
        LibraryPagesViewModel pages,
        ILogger<SessionSaver> logger)
    {
        _settings = settings;
        _session = session;
        _player = player;
        _pages = pages;
        _logger = logger;
    }

    /// <summary>Saves the window placement, volume, sort order and queue.</summary>
    /// <param name="placement">Where the window is, or <see langword="null"/> to keep the saved placement.</param>
    public void Save(WindowPlacement? placement)
    {
        var session = _session.Capture();
        Update(settings => _player.Capture(settings) with
        {
            Window = placement ?? settings.Window,
            Session = session,
            AlbumSort = _pages.SelectedSort.Order.ToString(),
        });
    }

    /// <summary>
    /// Saves only the window placement. While the app is still loading, the queue, volume and sort were not restored yet,
    /// so saving them would replace the last session with empty defaults.
    /// </summary>
    /// <param name="placement">Where the window is, or <see langword="null"/> to keep the saved placement.</param>
    public void SaveWindow(WindowPlacement? placement) =>
        Update(settings => settings with { Window = placement ?? settings.Window });

    private void Update(Func<UserSettings, UserSettings> change)
    {
        try
        {
            _settings.Update(change);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogSessionNotSaved(ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not save the session: {Reason}")]
    private partial void LogSessionNotSaved(string reason);
}
