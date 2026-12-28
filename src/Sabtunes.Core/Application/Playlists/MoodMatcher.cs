using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Tells how well songs fit a mood: by their tags where the tag model heard them, else by their measured sound compared with
/// the rest of the library, and by their genre.
/// </summary>
/// <remarks>
/// Energy is easy to hear in the measured numbers, happy or sad much less so.
/// </remarks>
internal sealed class MoodMatcher
{
    // A song that fits at least this well has the mood.
    private const double LowestFit = 0.68;

    // The same by tags, where it is a place among all songs: the best fifth has the mood.
    private const double LowestTagFit = 0.8;

    // What the right kind of music adds.
    private const double GenreBonus = 0.15;

    // Only the genre is known: good enough, but songs that sound right go first.
    private const double GenreOnlyFit = 0.7;

    // What energy is made of.
    private const double LoudnessShare = 0.45;
    private const double PulseShare = 0.4;
    private const double TrebleShare = 0.15;

    // Songs with more treble than this share of the library are harsh.
    private const double HarshTreble = 0.9;

    private readonly MoodProfile _profile;
    private readonly MoodTagMatcher _tags;
    private readonly LibraryGenres _genres;
    private readonly IReadOnlyDictionary<string, SongSound> _sounds;
    private readonly double[] _loudness;
    private readonly double[] _treble;
    private readonly double[] _pulse;
    private readonly double[] _major;

    /// <summary>Initializes a new instance of the <see cref="MoodMatcher"/> class.</summary>
    /// <param name="mood">The mood; not <see cref="SongMood.Any"/>.</param>
    /// <param name="genres">The genres of the library.</param>
    /// <param name="facts">What is known about the songs.</param>
    public MoodMatcher(SongMood mood, LibraryGenres genres, AutoPlaylistFacts facts)
    {
        _profile = MoodProfile.Of(mood);
        _genres = genres;
        _sounds = facts.Sounds;
        _tags = new MoodTagMatcher(mood, facts.Tags);
        _loudness = Sorted(sound => sound.Loudness);
        _treble = Sorted(sound => sound.Brightness);
        _pulse = Sorted(sound => sound.Pulse);
        _major = Sorted(sound => sound.Major);
    }

    /// <summary>Gets how well a song fits.</summary>
    /// <param name="track">The song.</param>
    /// <returns>0 when it does not have the mood, else up to 1 for perfectly.</returns>
    public double FitOf(Track track)
    {
        var (fit, lowest) = _tags.FitOf(track.Path) is { } tagFit ? (tagFit, LowestTagFit) : (SoundFitOf(track), LowestFit);
        return fit >= lowest ? fit : 0;
    }

    private static double PlaceOf(double value, double[] sorted)
    {
        var index = Array.BinarySearch(sorted, value);
        return (double)(index < 0 ? ~index : index) / sorted.Length;
    }

    private double SoundFitOf(Track track)
    {
        var hasGenre = _genres.FamiliesOf(track).Overlaps(_profile.Families);
        if (!_sounds.TryGetValue(track.Path, out var sound))
        {
            return hasGenre ? GenreOnlyFit : 0;
        }

        var treble = PlaceOf(sound.Brightness, _treble);
        if (_profile.IsCalm && treble > HarshTreble)
        {
            return 0;
        }

        var pulse = PlaceOf(sound.Pulse, _pulse);
        var energy = (LoudnessShare * PlaceOf(sound.Loudness, _loudness))
            + (PulseShare * pulse)
            + (TrebleShare * treble);
        var distance = new[]
        {
            Math.Abs(energy - _profile.Energy ?? 0),
            Math.Abs(PlaceOf(sound.Major, _major) - _profile.Brightness ?? 0),
            Math.Abs(pulse - _profile.Pulse ?? 0),
        }.Max();
        return Math.Min(1, 1 - distance + (hasGenre ? GenreBonus : 0));
    }

    private double[] Sorted(Func<SongSound, double> value) => _sounds.Values.Select(value).Order().ToArray();
}
