using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Playback;

namespace Sabtunes.Core.Application.Settings;

/// <summary>
/// Settings the user changes from the app, and the state restored at the next start.
/// </summary>
public sealed record UserSettings
{
    /// <summary>The volume used before anything was saved.</summary>
    public const double DefaultVolume = 1;

    /// <summary>Gets what the user was asked at the first start, or <see langword="null"/> before that.</summary>
    public Preferences? Preferences { get; init; }

    /// <summary>Gets the installations whose first start this user has seen; see <see cref="WelcomeService"/>.</summary>
    public IReadOnlyList<string> WelcomedInstallations { get; init; } = [];

    /// <summary>Gets the library folders.</summary>
    public IReadOnlyList<string> MusicFolders { get; init; } = [];

    /// <summary>Gets the main window's last position and size, or <see langword="null"/> before the first close.</summary>
    public WindowPlacement? Window { get; init; }

    /// <summary>Gets where the window last was while it was small, or <see langword="null"/> when it never was.</summary>
    public WindowPlacement? SmallWindow { get; init; }

    /// <summary>Gets a value indicating whether the small window stays in front of other programs.</summary>
    public bool IsSmallWindowPinned { get; init; }

    /// <summary>Gets the volume, from 0 to 1.</summary>
    public double Volume { get; init; } = DefaultVolume;

    /// <summary>Gets the output device and what may change the sound.</summary>
    public SoundSettings Sound { get; init; } = new();

    /// <summary>Gets what plays once a track or the queue ends.</summary>
    public RepeatMode Repeat { get; init; }

    /// <summary>Gets a value indicating whether shuffle is on.</summary>
    public bool IsShuffled { get; init; }

    /// <summary>Gets the queue and position at the last close, or <see langword="null"/> when nothing was queued.</summary>
    public PlaybackSession? Session { get; init; }

    /// <summary>Gets the album order from before <see cref="AlbumView"/>, which starts with it. Not written any more.</summary>
    public string AlbumSort { get; init; } = "";

    /// <summary>Gets how pages with albums and artists are shown, or <see langword="null"/> until that was changed once.</summary>
    public PageView? AlbumView { get; init; }

    /// <summary>Gets how playlists are shown.</summary>
    public PageView PlaylistView { get; init; } = new();

    /// <summary>Gets the pages that are shown in a way of their own, by <see cref="PageKeys"/>.</summary>
    public IReadOnlyDictionary<string, PageView> OwnPageViews { get; init; } = new Dictionary<string, PageView>();

    /// <summary>Gets the albums and playlists in the top bar, in order.</summary>
    public IReadOnlyList<Pin> Pins { get; init; } = [];

    /// <summary>Gets the hotkeys the user changed; see <see cref="Hotkeys.HotkeyService"/>.</summary>
    public IReadOnlyDictionary<string, string> Hotkeys { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the ids of the plugins that are turned on; see <see cref="Plugins.PluginService"/>.</summary>
    public IReadOnlyList<string> EnabledPlugins { get; init; } = [];
}
