using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Finds other songs for the places of those the user took out of an auto-playlist. Pure, like <see cref="AutoPlaylist"/>.
/// </summary>
internal static class SongReplacement
{
    // Enough to find one by an artist who is not in the playlist yet.
    private const int CandidateCount = 50;

    // The same recording differs a little between albums; another song with the same title, such as "Untitled", more.
    private static readonly TimeSpan SameLength = TimeSpan.FromSeconds(3);

    /// <summary>Finds songs together with their copies on other albums.</summary>
    /// <param name="library">Every song in the library.</param>
    /// <param name="paths">The files of the songs.</param>
    /// <returns>Their files and those of the copies.</returns>
    public static HashSet<string> WithCopies(IReadOnlyList<Track> library, IEnumerable<string> paths)
    {
        var files = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (files.Count > 0)
        {
            var songs = library.Where(track => files.Contains(track.Path)).ToLookup(SongOf);
            files.UnionWith(library
                .Where(track => songs[SongOf(track)].Any(song => (song.Duration - track.Duration).Duration() <= SameLength))
                .Select(track => track.Path));
        }

        return files;
    }

    /// <summary>Finds a song to add to a shuffled playlist.</summary>
    /// <param name="rule">The playlist's rule.</param>
    /// <param name="library">Every song in the library.</param>
    /// <param name="shown">The songs the playlist holds.</param>
    /// <param name="facts">What is known about the songs.</param>
    /// <param name="random">The chance.</param>
    /// <returns>The song, or <see langword="null"/> when no other one matches.</returns>
    public static Track? Find(
        AutoPlaylistRule rule, IReadOnlyList<Track> library, IReadOnlyList<Track> shown, AutoPlaylistFacts facts, Random random)
    {
        var others = WithCopies(library, shown.Select(track => track.Path));
        others.UnionWith(facts.LeftOut);
        var candidates = AutoPlaylist.Evaluate(rule with { Limit = CandidateCount }, library, facts with { LeftOut = others }, random);
        var artists = shown.Select(track => LeadArtist.KeyOf(track.Artist)).ToHashSet(StringComparer.Ordinal);
        return candidates.FirstOrDefault(track => !artists.Contains(LeadArtist.KeyOf(track.Artist))) ?? (candidates.Count > 0 ? candidates[0] : null);
    }

    private static (string Artist, string Title) SongOf(Track track) =>
        (track.Artist.ToUpperInvariant(), track.Title.ToUpperInvariant());
}
