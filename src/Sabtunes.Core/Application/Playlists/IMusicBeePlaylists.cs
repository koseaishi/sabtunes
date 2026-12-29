namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// The playlists MusicBee has on this computer.
/// </summary>
/// <remarks>Blocking file I/O: call from a background thread.</remarks>
public interface IMusicBeePlaylists
{
    /// <summary>Looks for the playlists in all of MusicBee's libraries. Nothing there is changed.</summary>
    /// <returns>The playlists; none if MusicBee is not used here.</returns>
    ForeignPlaylists Find();
}
