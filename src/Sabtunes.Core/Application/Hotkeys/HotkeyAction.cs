namespace Sabtunes.Core.Application.Hotkeys;

/// <summary>
/// Everything a hotkey can do. The names are written to the settings file, so renaming one loses its saved keys.
/// </summary>
public enum HotkeyAction
{
    /// <summary>Plays or pauses.</summary>
    PlayPause,

    /// <summary>Skips to the next song.</summary>
    NextTrack,

    /// <summary>Goes back a song.</summary>
    PreviousTrack,

    /// <summary>Jumps ahead within the song.</summary>
    SeekForward,

    /// <summary>Jumps back within the song.</summary>
    SeekBackward,

    /// <summary>Turns the volume up a step.</summary>
    VolumeUp,

    /// <summary>Turns the volume down a step.</summary>
    VolumeDown,

    /// <summary>Silences the music, or brings it back.</summary>
    Mute,

    /// <summary>Turns shuffle on or off.</summary>
    Shuffle,

    /// <summary>Goes to the next repeat mode.</summary>
    Repeat,

    /// <summary>Likes the song that plays, or takes that back.</summary>
    Like,

    /// <summary>Puts the cursor in the search box.</summary>
    GoToSearch,

    /// <summary>Shows the album grid and moves the keyboard there.</summary>
    GoToAlbums,

    /// <summary>Moves the keyboard to the playlists.</summary>
    GoToPlaylists,

    /// <summary>Moves the keyboard to the queue.</summary>
    GoToQueue,

    /// <summary>Opens or closes the playlists panel.</summary>
    ToggleLibraryPanel,

    /// <summary>Shows playlists as a grid or as a list.</summary>
    TogglePlaylistGrid,

    /// <summary>Folds or unfolds the now playing and queue panel.</summary>
    ToggleRightPanel,

    /// <summary>Opens or closes the audio picture.</summary>
    ToggleSoundPicture,

    /// <summary>Brings the window to the front, or minimizes it when it is there already.</summary>
    ShowOrHideWindow,

    /// <summary>Opens the settings.</summary>
    OpenSettings,

    /// <summary>Scans the music folders.</summary>
    RescanLibrary,
}
