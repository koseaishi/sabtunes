using System.Globalization;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Keeps the names of playlists apart.
/// </summary>
internal static class PlaylistNames
{
    /// <summary>Adds a number to a name that is taken.</summary>
    /// <param name="name">The wanted name.</param>
    /// <param name="others">The playlists it must differ from.</param>
    /// <returns>A name none of them has, whatever its case.</returns>
    public static string MakeUnique(string name, IEnumerable<Playlist> others)
    {
        var taken = others.Select(playlist => playlist.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unique = name;
        for (var number = 2; taken.Contains(unique); number++)
        {
            unique = string.Create(CultureInfo.InvariantCulture, $"{name} {number}");
        }

        return unique;
    }
}
