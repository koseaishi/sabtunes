using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Application.Tagging;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Tells which mood a single song has, by the same rules that pick the songs of a mix.
/// </summary>
/// <param name="library">The library.</param>
/// <param name="sounds">What the songs sound like.</param>
/// <param name="tags">The songs' tags.</param>
/// <param name="time">The clock.</param>
public sealed class SongMoodService(ILibraryRepository library, ISongSoundRepository sounds, SongTagService tags, TimeProvider time)
{
    /// <summary>Finds the mood a song fits best.</summary>
    /// <param name="track">The song.</param>
    /// <param name="cancellationToken">Stops looking.</param>
    /// <returns>The mood; <see cref="SongMood.Any"/> when it has none of them, or nothing is known about it.</returns>
    public Task<SongMood> FindAsync(Track track, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(track);
        return Task.Run(() => Find(track, cancellationToken), cancellationToken);
    }

    private SongMood Find(Track track, CancellationToken cancellationToken)
    {
        // A mood is a place among all songs, so the whole library is needed for one of them.
        var genres = new LibraryGenres(library.GetAllTracks());
        cancellationToken.ThrowIfCancellationRequested();
        var facts = new AutoPlaylistFacts { NowUtc = time.GetUtcNow().UtcDateTime, Sounds = sounds.GetSounds(), Tags = tags.GetTags() };
        var best = (Mood: SongMood.Any, Fit: 0d);
        foreach (var mood in Enum.GetValues<SongMood>().Where(mood => mood != SongMood.Any))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fit = new MoodMatcher(mood, genres, facts).FitOf(track);
            if (fit > best.Fit)
            {
                best = (mood, fit);
            }
        }

        return best.Mood;
    }
}
