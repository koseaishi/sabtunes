namespace Sabtunes.Core.Application.Hotkeys;


/// <summary>
/// The central list of everything that can have a hotkey, in the order it is shown.
/// </summary>
/// <remarks>
/// The keys that work everywhere use Ctrl+Alt with keys that type nothing: with a letter, they would take
/// AltGr characters away from other programs on many keyboards.
/// </remarks>
public static class HotkeyCatalog
{
    private const string Song = "Song";
    private const string GoTo = "Go to";
    private const string App = "Sabtunes";

    /// <summary>Gets every action.</summary>
    public static IReadOnlyList<HotkeyDefinition> All { get; } =
    [
        Define(HotkeyAction.PlayPause, Song, "Play or pause", "Space", "Ctrl+Alt+Space"),
        Define(HotkeyAction.NextTrack, Song, "Next song", "Ctrl+Right", "Ctrl+Alt+Right"),
        Define(HotkeyAction.PreviousTrack, Song, "Previous song", "Ctrl+Left", "Ctrl+Alt+Left"),
        Define(HotkeyAction.SeekForward, Song, "Skip ahead 5 seconds", "Alt+Right", "Ctrl+Alt+Shift+Right") with { Repeats = true },
        Define(HotkeyAction.SeekBackward, Song, "Skip back 5 seconds", "Alt+Left", "Ctrl+Alt+Shift+Left") with { Repeats = true },
        Define(HotkeyAction.VolumeUp, Song, "Volume up", "Ctrl+Up", "Ctrl+Alt+PageUp") with { Repeats = true },
        Define(HotkeyAction.VolumeDown, Song, "Volume down", "Ctrl+Down", "Ctrl+Alt+PageDown") with { Repeats = true },
        Define(HotkeyAction.Mute, Song, "Mute", "Ctrl+M", "Ctrl+Alt+End"),
        Define(HotkeyAction.Shuffle, Song, "Shuffle", "Ctrl+S", "Ctrl+Alt+Shift+PageUp"),
        Define(HotkeyAction.Repeat, Song, "Repeat", "Ctrl+R", "Ctrl+Alt+Shift+PageDown"),
        Define(HotkeyAction.Like, Song, "Like or unlike the song that plays", "F", null),
        Define(HotkeyAction.GoToSearch, GoTo, "Search", "Ctrl+F", null),
        Define(HotkeyAction.GoToAlbums, GoTo, "Albums", "A", null),
        Define(HotkeyAction.GoToPlaylists, GoTo, "Playlists", "Ctrl+D2", null),
        Define(HotkeyAction.GoToQueue, GoTo, "Queue", "Ctrl+D3", null),
        Define(HotkeyAction.ShowOrHideWindow, App, "Show or minimize the window", null, "Ctrl+Alt+Home"),
        Define(HotkeyAction.ToggleLibraryPanel, App, "Open or close the playlists panel", "S", null),
        Define(HotkeyAction.TogglePlaylistGrid, App, "Playlists as grid or list", "Ctrl+G", null),
        Define(HotkeyAction.ToggleRightPanel, App, "Open or close now playing", "D", null),
        Define(HotkeyAction.ToggleSoundPicture, App, "Open or close the audio picture", "X", null),
        Define(HotkeyAction.RescanLibrary, App, "Rescan library", "F5", null),
        Define(HotkeyAction.OpenSettings, App, "Settings", "Ctrl+OemComma", null),
    ];

    /// <summary>Gets one action.</summary>
    /// <param name="action">The action.</param>
    /// <returns>Its entry.</returns>
    public static HotkeyDefinition Get(HotkeyAction action) => All.First(definition => definition.Action == action);

    private static HotkeyDefinition Define(HotkeyAction action, string group, string title, string? inApp, string? anywhere) =>
        new(action, group, title, KeyChord.Parse(inApp), KeyChord.Parse(anywhere));
}
