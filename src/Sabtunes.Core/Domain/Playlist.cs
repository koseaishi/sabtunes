namespace Sabtunes.Core.Domain;

/// <summary>
/// A playlist: either a list of songs the user put together, or an auto-playlist filled by a rule.
/// </summary>
/// <param name="Id">The database id.</param>
/// <param name="Name">The name shown in the sidebar.</param>
/// <param name="Rule">The rule of an auto-playlist; <see langword="null"/> for a normal playlist.</param>
public sealed record Playlist(long Id, string Name, AutoPlaylistRule? Rule = null)
{
    /// <summary>Gets whether a rule fills this playlist.</summary>
    public bool IsAuto => Rule is not null;
}
