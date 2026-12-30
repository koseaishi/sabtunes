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
    private readonly ILogger<SessionSaver> _logger;

    public SessionSaver(
        UserSettingsService settings,
        PlaybackSessionService session,
        PlayerViewModel player,
        ILogger<SessionSaver> logger)
    {
        _settings = settings;
        _session = session;
        _player = player;
        _logger = logger;
    }

    /// <summary>Saves the window placement, volume and queue.</summary>
    /// <param name="placements">Where the window is.</param>
    public void Save(WindowPlacements placements)
    {
        ArgumentNullException.ThrowIfNull(placements);

        var session = _session.Capture();
        Update(settings => _player.Capture(settings) with
        {
            Window = placements.Whole,
            SmallWindow = placements.Small,
            Session = session,
        });
    }

    /// <summary>
    /// Saves only the window placement. While the app is still loading, the queue and volume were not restored yet,
    /// so saving them would replace the last session with empty defaults.
    /// </summary>
    /// <param name="placements">Where the window is.</param>
    public void SaveWindow(WindowPlacements placements)
    {
        ArgumentNullException.ThrowIfNull(placements);
        Update(settings => settings with { Window = placements.Whole, SmallWindow = placements.Small });
    }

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
