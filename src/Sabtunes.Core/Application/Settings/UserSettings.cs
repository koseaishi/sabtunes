using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// Settings the user changes from the app, and the state restored at the next start.
/// </summary>
public sealed record UserSettings
{
    /// <summary>The volume used before anything was saved.</summary>
    public const double DefaultVolume = 1;

    /// <summary>Gets the library folders.</summary>
    public IReadOnlyList<string> MusicFolders { get; init; } = [];

    /// <summary>Gets the main window's last position and size, or <see langword="null"/> before the first close.</summary>
    public WindowPlacement? Window { get; init; }

    /// <summary>Gets the volume, from 0 to 1.</summary>
    public double Volume { get; init; } = DefaultVolume;

    /// <summary>Gets what plays once a track or the queue ends.</summary>
    public RepeatMode Repeat { get; init; }

    /// <summary>Gets a value indicating whether shuffle is on.</summary>
    public bool IsShuffled { get; init; }

    /// <summary>Gets the queue and position at the last close, or <see langword="null"/> when nothing was queued.</summary>
    public PlaybackSession? Session { get; init; }

    /// <summary>Gets how the album grid was sorted.</summary>
    public string AlbumSort { get; init; } = "";

    /// <summary>Gets the albums and playlists in the top bar, in order.</summary>
    public IReadOnlyList<Pin> Pins { get; init; } = [];

    /// <summary>Gets the hotkeys the user changed; see <see cref="Hotkeys.HotkeyService"/>.</summary>
    public IReadOnlyDictionary<string, string> Hotkeys { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the ids of the plugins that are turned on; see <see cref="Plugins.PluginService"/>.</summary>
    public IReadOnlyList<string> EnabledPlugins { get; init; } = [];
}

/// <summary>
/// Where the main window was.
/// </summary>
/// <param name="Left">Left edge, in device-independent pixels.</param>
/// <param name="Top">Top edge, in device-independent pixels.</param>
/// <param name="Width">Width when not maximized.</param>
/// <param name="Height">Height when not maximized.</param>
/// <param name="IsMaximized">Whether the window was maximized.</param>
public sealed record WindowPlacement(double Left, double Top, double Width, double Height, bool IsMaximized);

/// <summary>
/// What was queued and playing when the app closed.
/// </summary>
/// <param name="QueuePaths">The queue, as file paths.</param>
/// <param name="CurrentIndex">The index of the current track in <paramref name="QueuePaths"/>.</param>
/// <param name="PositionSeconds">How far into the current track playback was.</param>
public sealed record PlaybackSession(IReadOnlyList<string> QueuePaths, int CurrentIndex, double PositionSeconds)
{
    /// <summary>Gets the entries playback jumped past, by index. Empty in settings saved before this existed.</summary>
    public IReadOnlyList<int> PassedOver { get; init; } = [];

    /// <summary>Gets the order from before shuffling, as indexes into the queue. Empty when shuffle was off.</summary>
    public IReadOnlyList<int> OriginalOrder { get; init; } = [];
}
