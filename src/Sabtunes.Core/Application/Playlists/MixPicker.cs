using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Playlists;

/// <summary>
/// Puts a mix together: random, but from as many artists as possible, none of them in a run, and with fewer songs that were
/// played just now.
/// </summary>
/// <remarks>
/// For each song a few are drawn at random and the best of them is taken. One loses points for each song of its artist and
/// album in the mix, when its kind of music was just taken, or when it was played lately, and gains some for being liked.
/// </remarks>
internal sealed class MixPicker
{
    // More would make every mix the same best songs, fewer let more repeats through.
    private const int DrawCount = 24;

    // The chance part, so that the same songs do not win every time.
    private const double ChanceWeight = 0.5;

    // For each song of the same artist or album in the mix.
    private const double ArtistCost = 1;
    private const double AlbumCost = 0.5;

    // For how many songs a kind of music is noticed, and how much it costs right after the first one.
    private const int FamilyGap = 3;
    private const double FamilyCost = 0.4;

    private const double FreshAfterDays = 14;
    private const double JustPlayedCost = 0.8;
    private const double LikedBonus = 0.3;
    private const double StarBonus = 0.15;
    private const int NeutralStars = 3;

    private readonly AutoPlaylistFacts _facts;
    private readonly LibraryGenres _genres;
    private readonly Random _random;

    private readonly Dictionary<string, int> _countByArtist = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _countByAlbum = new(StringComparer.Ordinal);
    private readonly Dictionary<GenreFamily, int> _lastByFamily = [];

    /// <summary>Initializes a new instance of the <see cref="MixPicker"/> class, for one mix.</summary>
    /// <param name="facts">What is known about the songs.</param>
    /// <param name="genres">The genres of the library.</param>
    /// <param name="random">The chance.</param>
    public MixPicker(AutoPlaylistFacts facts, LibraryGenres genres, Random random)
    {
        _facts = facts;
        _genres = genres;
        _random = random;
    }

    /// <summary>Puts the mix together.</summary>
    /// <param name="tracks">The songs to choose from. Of a song that is there twice, one is taken.</param>
    /// <param name="fitOf">How well a song fits, from 0 to 1.</param>
    /// <param name="count">The most songs to take.</param>
    /// <returns>The mix, in order.</returns>
    public IReadOnlyList<Track> Pick(IEnumerable<Track> tracks, Func<Track, double> fitOf, int count)
    {
        var shuffled = tracks.ToArray();
        _random.Shuffle(shuffled);
        var left = shuffled.DistinctBy(track => (track.Artist.ToUpperInvariant(), track.Title.ToUpperInvariant()))
            .Select(track => new Candidate(track, LeadArtist.KeyOf(track.Artist), fitOf(track) + ScoreOf(track)))
            .ToList();

        var mix = new List<Candidate>();
        while (mix.Count < count && left.Count > 0)
        {
            var best = Enumerable.Range(0, Math.Min(DrawCount, left.Count))
                .Select(_ => _random.Next(left.Count))
                .MaxBy(index => left[index].Score + (ChanceWeight * _random.NextDouble()) - RepeatCostOf(left[index], mix.Count));
            var song = left[best];

            // The order of what is left does not matter, so the last one fills the gap.
            left[best] = left[^1];
            left.RemoveAt(left.Count - 1);
            Remember(song, mix.Count);
            mix.Add(song);
        }

        // First each artist's albums, then the artists.
        var byAlbum = EvenSpread.Shuffle(mix, song => song.Track.AlbumKey, _random);
        return EvenSpread.Shuffle(byAlbum, song => song.Artist, _random).Select(song => song.Track).ToList();
    }

    private double ScoreOf(Track track)
    {
        var rating = _facts.RatingOf(track);
        var score = (rating.IsLiked ? LikedBonus : 0) + (rating.Stars > 0 ? (rating.Stars - NeutralStars) * StarBonus : 0);
        if (_facts.Stats.TryGetValue(track.Path, out var stats))
        {
            var days = Math.Max(0, (_facts.NowUtc - stats.LastPlayedUtc).TotalDays);
            score -= JustPlayedCost * Math.Max(0, 1 - (days / FreshAfterDays));
        }

        return score;
    }

    private double RepeatCostOf(Candidate song, int place) =>
        (ArtistCost * _countByArtist.GetValueOrDefault(song.Artist))
        + (AlbumCost * _countByAlbum.GetValueOrDefault(song.Track.AlbumKey))
        + _genres.FamiliesOf(song.Track).Select(family => FamilyCostOf(family, place)).DefaultIfEmpty().Max();

    private double FamilyCostOf(GenreFamily family, int place) => _lastByFamily.TryGetValue(family, out var before)
        ? FamilyCost * Math.Max(0, FamilyGap + 1 - (place - before)) / FamilyGap
        : 0;

    private void Remember(Candidate song, int place)
    {
        _countByArtist[song.Artist] = _countByArtist.GetValueOrDefault(song.Artist) + 1;
        _countByAlbum[song.Track.AlbumKey] = _countByAlbum.GetValueOrDefault(song.Track.AlbumKey) + 1;
        foreach (var family in _genres.FamiliesOf(song.Track))
        {
            _lastByFamily[family] = place;
        }
    }

    // A song that can be taken: its main artist (LeadArtist), and its points apart from what is in the mix already.
    private readonly record struct Candidate(Track Track, string Artist, double Score);
}
