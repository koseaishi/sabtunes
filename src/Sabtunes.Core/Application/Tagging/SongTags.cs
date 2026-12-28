namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// The tags of all songs: what the model heard, corrected by the user. Does not change.
/// </summary>
public sealed class SongTags
{
    // From here on a song has the tag. The model is sure of styles and instruments in different ways.
    private const double LeastStyleScore = 0.15;
    private const double LeastInstrumentScore = 0.3;

    // Of moods it is never sure. The songs that have one are those of the library it fits best.
    private const double LeastMoodScore = 0.05;
    private const double MoodShare = 0.1;

    // Keeps a tag that hardly any song has from outweighing all others.
    private const double RareTagScore = 0.02;

    // What music is used for says nothing to a listener.
    private static readonly HashSet<string> Unshown =
        new(["advertising", "background", "commercial", "corporate", "documentary", "trailer"], StringComparer.OrdinalIgnoreCase);

    private readonly IReadOnlyList<SongTag> _tags;
    private readonly Dictionary<string, Half[]> _scores;
    private readonly ILookup<string, SongTagEdit> _edits;
    private readonly ILookup<string, int> _placesByName;
    private readonly double[] _means;
    private readonly double[] _leastScores;

    /// <summary>Initializes a new instance of the <see cref="SongTags"/> class.</summary>
    /// <param name="tags">The tags the model knows.</param>
    /// <param name="scores">How well each of them fits, by file path.</param>
    /// <param name="edits">What the user changed.</param>
    public SongTags(IReadOnlyList<SongTag> tags, IReadOnlyDictionary<string, Half[]> scores, IEnumerable<SongTagEdit> edits)
    {
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentNullException.ThrowIfNull(scores);

        _tags = tags;
        _scores = scores.Where(song => tags.Count > 0 && song.Value.Length == tags.Count)
            .ToDictionary(song => song.Key, song => song.Value, StringComparer.OrdinalIgnoreCase);
        _edits = edits.ToLookup(edit => edit.Path, StringComparer.OrdinalIgnoreCase);
        _placesByName = Enumerable.Range(0, tags.Count).ToLookup(place => tags[place].Name, StringComparer.OrdinalIgnoreCase);
        _means = FindMeans();
        _leastScores = Enumerable.Range(0, tags.Count).Select(FindLeastScore).ToArray();
    }

    /// <summary>Gets the tags of a library nobody listened to.</summary>
    public static SongTags None { get; } = new([], new Dictionary<string, Half[]>(), []);

    /// <summary>Gets the files the model heard.</summary>
    internal IReadOnlyCollection<string> HeardPaths => _scores.Keys;

    /// <summary>Gets the tags of a song: those the user gave it, then styles, moods and instruments, the surest first.</summary>
    /// <param name="path">The file.</param>
    /// <returns>Their names.</returns>
    public IReadOnlyList<string> Of(string path)
    {
        var edits = _edits[path].ToList();
        return edits.Where(edit => edit.IsAdded).Select(edit => edit.Tag)
            .Concat(HeardIn(path).Where(tag => !Unshown.Contains(tag)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Except(edits.Where(edit => !edit.IsAdded).Select(edit => edit.Tag), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Finds the songs that have every tag of a list.</summary>
    /// <param name="wanted">The tags, separated by commas. A part is enough: "guitar" is also an acoustic guitar.</param>
    /// <returns>Tells of a file whether it has them all. Without any tags, every file does.</returns>
    public Func<string, bool> Having(string wanted)
    {
        var names = Playlists.GenreText.Split(wanted);
        var places = names.Select(FindPlaces).ToArray();
        return path =>
        {
            if (names.Count == 0)
            {
                return true;
            }

            if (_edits.Contains(path))
            {
                var tags = Of(path);
                return names.All(name => tags.Any(tag => IsNamed(tag, name)));
            }

            return _scores.TryGetValue(path, out var scores)
                && places.All(options => options.Any(place => (double)scores[place] >= _leastScores[place]));
        };
    }

    /// <summary>Gets what the user said about a tag of a song.</summary>
    /// <param name="path">The file.</param>
    /// <param name="tags">The tags; the first one the user changed counts.</param>
    /// <returns>Whether it has the tag, or <see langword="null"/> when the user said nothing.</returns>
    internal bool? EditOf(string path, IReadOnlySet<string> tags) =>
        _edits[path].Where(edit => tags.Contains(edit.Tag)).OrderByDescending(edit => edit.IsAdded).FirstOrDefault()?.IsAdded;

    /// <summary>Gets how much of some tags the model heard in a song, compared with the rest of the library.</summary>
    /// <param name="path">One of <see cref="HeardPaths"/>.</param>
    /// <param name="tags">The tags.</param>
    /// <returns>A number that is higher the better they fit.</returns>
    internal double WeightOf(string path, IEnumerable<string> tags)
    {
        var scores = _scores[path];
        return tags.SelectMany(tag => _placesByName[tag]).Sum(place => (double)scores[place] / (_means[place] + RareTagScore));
    }

    /// <summary>Gets how sure the model is of the surest of some tags.</summary>
    /// <param name="path">One of <see cref="HeardPaths"/>.</param>
    /// <param name="tags">The tags.</param>
    /// <returns>From 0 to 1.</returns>
    internal double HighestScoreOf(string path, IEnumerable<string> tags)
    {
        var scores = _scores[path];
        return tags.SelectMany(tag => _placesByName[tag]).Select(place => (double)scores[place]).DefaultIfEmpty().Max();
    }

    private static bool IsNamed(string tag, string simplified) =>
        Playlists.GenreText.Split(tag).Any(name => name.Contains(simplified, StringComparison.Ordinal));

    private int[] FindPlaces(string simplified) => Enumerable.Range(0, _tags.Count)
        .Where(place => !Unshown.Contains(_tags[place].Name) && IsNamed(_tags[place].Name, simplified))
        .ToArray();

    private IEnumerable<string> HeardIn(string path) => _scores.TryGetValue(path, out var scores)
        ? Enumerable.Range(0, _tags.Count)
            .Where(place => (double)scores[place] >= _leastScores[place])
            .OrderBy(place => _tags[place].Kind)
            .ThenByDescending(place => scores[place])
            .Select(place => _tags[place].Name)
        : [];

    private double[] FindMeans()
    {
        var sums = new double[_tags.Count];
        foreach (var scores in _scores.Values)
        {
            for (var place = 0; place < sums.Length; place++)
            {
                sums[place] += (double)scores[place];
            }
        }

        return sums.Select(sum => sum / Math.Max(1, _scores.Count)).ToArray();
    }

    private double FindLeastScore(int place)
    {
        if (_tags[place].Kind != SongTagKind.Mood)
        {
            return _tags[place].Kind == SongTagKind.Style ? LeastStyleScore : LeastInstrumentScore;
        }

        var sorted = _scores.Values.Select(scores => (double)scores[place]).OrderDescending().ToArray();
        return sorted.Length == 0 ? 1 : Math.Max(LeastMoodScore, sorted[(int)(sorted.Length * MoodShare)]);
    }
}
