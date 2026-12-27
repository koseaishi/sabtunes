namespace Sabtunes.Plugins.CoverSearch;

/// <summary>
/// An album that gets a new cover.
/// </summary>
/// <param name="Artist">The album artist.</param>
/// <param name="Title">The album title.</param>
/// <param name="Tracks">Its songs.</param>
public sealed record AlbumToCover(string Artist, string Title, IReadOnlyList<PluginTrack> Tracks)
{
    /// <summary>Gets the folders its songs are in; more than one for an album in disc folders.</summary>
    public IReadOnlyList<string> Folders { get; } = Tracks
        .Select(track => Path.GetDirectoryName(track.Path))
        .OfType<string>()
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>Sorts songs into their albums, in the order given.</summary>
    /// <param name="tracks">The songs.</param>
    /// <returns>The albums.</returns>
    public static IReadOnlyList<AlbumToCover> From(IEnumerable<PluginTrack> tracks) => tracks
        .GroupBy(track => (Artist: track.AlbumArtist.Trim().ToUpperInvariant(), Album: track.Album.Trim().ToUpperInvariant()))
        .Select(album => new AlbumToCover(album.First().AlbumArtist, album.First().Album, album.ToList()))
        .ToList();
}
