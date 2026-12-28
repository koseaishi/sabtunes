using Sabtunes.Core.Application.Tagging;
using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Tells how well songs fit a mood by their tags.
/// </summary>
internal sealed class MoodTagMatcher
{
    // Songs that sound like noise are not calm, however slow and quiet they are.
    private const double LeastNoiseScore = 0.15;

    private static readonly string[] NoiseTags = ["Noise", "Rhythmic Noise", "Noisecore", "Power Electronics"];

    private static readonly Dictionary<SongMood, string[]> TagsByMood = new()
    {
        [SongMood.Energetic] = ["energetic", "powerful", "fast", "sport", "action"],
        [SongMood.Happy] = ["happy", "fun", "upbeat", "positive", "uplifting"],
        [SongMood.Chill] = ["relaxing", "calm", "meditative", "soft"],
        [SongMood.Melancholic] = ["sad", "melancholic", "emotional", "ballad"],
        [SongMood.Dreamy] = ["dream", "space", "soundscape", "Dream Pop", "Shoegaze", "Ethereal"],
        [SongMood.Dark] = ["dark", "Darkwave", "Dark Ambient", "Industrial", "Black Metal", "Doom Metal"],
    };

    private readonly SongTags _tags;
    private readonly HashSet<string> _wanted;
    private readonly bool _isCalm;
    private readonly HashSet<string> _heard;
    private readonly double[] _weights;

    /// <summary>Initializes a new instance of the <see cref="MoodTagMatcher"/> class.</summary>
    /// <param name="mood">The mood; not <see cref="SongMood.Any"/>.</param>
    /// <param name="tags">The songs' tags.</param>
    public MoodTagMatcher(SongMood mood, SongTags tags)
    {
        _tags = tags;
        _wanted = new HashSet<string>(TagsByMood[mood], StringComparer.OrdinalIgnoreCase);
        _isCalm = MoodProfile.Of(mood).IsCalm;
        _heard = new HashSet<string>(tags.HeardPaths, StringComparer.OrdinalIgnoreCase);
        _weights = _heard.Select(path => tags.WeightOf(path, _wanted)).Order().ToArray();
    }

    /// <summary>Gets how well a song fits.</summary>
    /// <param name="path">The file.</param>
    /// <returns>Its place among all songs, from 0 for the worst to 1 for the best, or <see langword="null"/> when nothing is
    /// known about it.</returns>
    public double? FitOf(string path)
    {
        if (_tags.EditOf(path, _wanted) is { } isAdded)
        {
            return isAdded ? 1 : 0;
        }

        if (!_heard.Contains(path))
        {
            return null;
        }

        if (_isCalm && _tags.HighestScoreOf(path, NoiseTags) >= LeastNoiseScore)
        {
            return 0;
        }

        var place = Array.BinarySearch(_weights, _tags.WeightOf(path, _wanted));
        return (double)(place < 0 ? ~place : place) / _weights.Length;
    }
}
