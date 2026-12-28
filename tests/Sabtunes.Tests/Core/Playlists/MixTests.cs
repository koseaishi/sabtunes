using System.Globalization;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core.Playlists;

/// <summary>
/// Mixes and moods, on libraries where chance alone would give another result.
/// </summary>
public sealed class MixTests
{
    private const int Seeds = 20;

    private static readonly DateTime Now = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Mix_OneArtistHasMostSongs_IsNotPlayedTwiceInARow()
    {
        var tracks = Songs("Big", 200).Concat(Enumerable.Range(0, 40).SelectMany(artist => Songs($"Small {artist}", 3))).ToList();

        foreach (var mix in Mixes(tracks, new AutoPlaylistRule { Limit = 40 }, new AutoPlaylistFacts { NowUtc = Now }))
        {
            Assert.Equal(40, mix.Distinct().Count());
            Assert.DoesNotContain(mix.Zip(mix.Skip(1)), pair => pair.First.Artist == pair.Second.Artist);
            Assert.InRange(mix.Count(track => track.Artist == "Big"), 0, 3);
        }
    }

    [Fact]
    public void Mix_OfEverything_SpreadsABigArtistToTheVeryEnd()
    {
        var tracks = Songs("Big", 200).Concat(Enumerable.Range(0, 200).SelectMany(artist => Songs($"Small {artist}", 4))).ToList();

        foreach (var mix in Mixes(tracks, new AutoPlaylistRule(), new AutoPlaylistFacts { NowUtc = Now }).Take(5))
        {
            Assert.Equal(tracks.Count, mix.Distinct().Count());
            Assert.All(mix.Chunk(100), part => Assert.InRange(part.Count(track => track.Artist == "Big"), 14, 26));
            Assert.DoesNotContain(mix.Zip(mix.Skip(1)), pair => pair.First.Artist == pair.Second.Artist);
        }
    }

    [Theory]
    [InlineData(60, 30, 50, 20)]
    [InlineData(35, 25, 50, 25)]
    [InlineData(40, 60, 99, 40)]
    [InlineData(40, 60, 0, 40)]
    public void Mix_FewSongsMatch_DoesNotEndInABlockOfOneArtist(int bigCount, int otherCount, int limit, int mostOfBig)
    {
        var tracks = Songs("Big", bigCount).Concat(Enumerable.Range(0, otherCount).SelectMany(artist => Songs($"Small {artist}", 1))).ToList();

        foreach (var mix in Mixes(tracks, new AutoPlaylistRule { Limit = limit }, new AutoPlaylistFacts { NowUtc = Now }))
        {
            Assert.InRange(mix.Count(track => track.Artist == "Big"), 1, mostOfBig);
            Assert.DoesNotContain(mix.Zip(mix.Skip(1)), pair => pair.First.Artist == pair.Second.Artist);
        }
    }

    [Fact]
    public void Mix_OfOneArtist_SpreadsTheAlbums()
    {
        foreach (var mix in Mixes(Songs("Big", 30), new AutoPlaylistRule(), new AutoPlaylistFacts { NowUtc = Now }))
        {
            Assert.Equal(30, mix.Distinct().Count());
            Assert.DoesNotContain(mix.Zip(mix.Skip(1)), pair => pair.First.AlbumKey == pair.Second.AlbumKey);
        }
    }

    [Theory]
    [InlineData("ファミリー", "Family", false)]
    [InlineData("ファンタ", "Fanta")]
    [InlineData("パーティ", "Pati")]
    [InlineData("Ado feat. Someone", "Ado")]
    [InlineData("Ado (ft. Someone)", "Ado")]
    [InlineData("Ado; Someone", "ADO")]
    [InlineData("ヨルシカ", "Yorushika")]
    [InlineData("きゃりー", "Kyary", false)]
    [InlineData("しょっぷ", "Shoppu")]
    [InlineData("チャットモンチー", "Chattomonchi")]
    [InlineData("ASIAN KUNG-FU GENERATION", "ASIAN KUNG‐FU GENERATION")]
    [InlineData("Within Temptation", "Within", false)]
    [InlineData("!!!", "???", false)]
    public void LeadArtist_KnowsTheSameArtist(string artist, string other, bool isSame = true) =>
        Assert.Equal(isSame, LeadArtist.KeyOf(artist) == LeadArtist.KeyOf(other));

    [Fact]
    public void Mix_IsAnotherOneEveryTime()
    {
        var tracks = Enumerable.Range(0, 60).SelectMany(artist => Songs($"Artist {artist}", 3)).ToList();

        var mixes = Mixes(tracks, new AutoPlaylistRule { Limit = 30 }, new AutoPlaylistFacts { NowUtc = Now }).ToList();

        Assert.Equal(Seeds, mixes.Select(mix => string.Join('|', mix.Select(track => track.Path))).Distinct().Count());
        Assert.InRange(mixes.SelectMany(mix => mix).Distinct().Count(), 150, tracks.Count);
    }

    [Fact]
    public void Mix_PrefersLikedSongsToThosePlayedJustNow()
    {
        var tracks = Enumerable.Range(0, 200).SelectMany(artist => Songs($"Artist {artist}", 1)).ToList();
        var facts = new AutoPlaylistFacts
        {
            NowUtc = Now,
            Stats = tracks.Take(100).ToDictionary(track => track.Path, _ => new TrackPlayStats(1, Now.AddHours(-2))),
            Ratings = tracks.Skip(100).ToDictionary(track => track.Path, _ => new SongRating(Now, 0)),
        };

        var mixes = Mixes(tracks, new AutoPlaylistRule { Limit = 30 }, facts);

        Assert.All(mixes, mix => Assert.True(mix.Count(track => facts.Ratings.ContainsKey(track.Path)) > 27));
    }

    [Fact]
    public void Mix_SameSongOnTwoAlbums_IsTakenOnce()
    {
        var song = TestTracks.Create(@"C:\M\single.flac") with { Title = "Song" };
        var again = TestTracks.Create(@"C:\M\best-of.flac") with { Title = "song", Album = "Best of" };

        Assert.Single(Evaluate([song, again], new AutoPlaylistRule { Order = AutoPlaylistOrder.Mix }, new AutoPlaylistFacts { NowUtc = Now }, 1));
    }

    [Fact]
    public void Mood_GoesByTheSoundComparedWithTheLibrary()
    {
        var tracks = Songs("Artist", 100);
        var facts = new AutoPlaylistFacts
        {
            NowUtc = Now,
            Sounds = tracks.Select((track, index) => (track, index))
                .ToDictionary(song => song.track.Path, song => new SongSound(song.index - 100, 10 + (song.index * 0.01), song.index * 0.03, 0)),
        };

        var energetic = Evaluate(tracks, new AutoPlaylistRule { Mood = SongMood.Energetic }, facts, 1);

        Assert.InRange(energetic.Count, 10, 40);
        Assert.All(energetic, track => Assert.True(tracks.IndexOf(track) >= 60));
    }

    [Theory]
    [InlineData(SongMood.Chill)]
    [InlineData(SongMood.Melancholic)]
    [InlineData(SongMood.Dreamy)]
    public void CalmMood_LeavesNoiseOut(SongMood mood)
    {
        // Quiet and neither major nor minor, but harsher than all others.
        var noise = TestTracks.Create(@"C:\M\noise.flac") with { Artist = "Noise", Genre = "Ambient" };
        var tracks = Songs("Artist", 100);
        var sounds = tracks.Select((track, index) => (track, index))
            .ToDictionary(song => song.track.Path, song => new SongSound(song.index - 100, 10, song.index * 0.03, song.index * 0.01));
        sounds[noise.Path] = new SongSound(-75, 12, 0, 0.4);

        var mix = Evaluate([noise, .. tracks], new AutoPlaylistRule { Mood = mood }, new AutoPlaylistFacts { NowUtc = Now, Sounds = sounds }, 1);

        Assert.DoesNotContain(noise, mix);
    }

    [Fact]
    public void Mood_SoundNotMeasuredYet_GoesByTheGenreOfTheAlbumOrArtist()
    {
        var tagged = TestTracks.Create(@"C:\M\a.flac") with { Artist = "Band", Genre = "Death Metal" };
        var sameArtist = TestTracks.Create(@"C:\M\b.flac") with { Artist = "Band", Album = "Untagged" };
        var unknown = TestTracks.Create(@"C:\M\c.flac") with { Artist = "Nobody", Album = "Unknown" };
        var facts = new AutoPlaylistFacts { NowUtc = Now };

        Track[] library = [tagged, sameArtist, unknown];

        Assert.Equal([tagged, sameArtist], Evaluate(library, new AutoPlaylistRule { Mood = SongMood.Dark }, facts, 1).OrderBy(track => track.Path));
        Assert.Equal([tagged, sameArtist], Evaluate(library, new AutoPlaylistRule { Genre = "metal" }, facts, 1).OrderBy(track => track.Path));
    }

    private static List<Track> Songs(string artist, int count) => Enumerable.Range(0, count)
        .Select(number => TestTracks.Create(string.Create(CultureInfo.InvariantCulture, $@"C:\M\{artist}\{number}.flac")) with
        {
            Artist = artist,
            Album = string.Create(CultureInfo.InvariantCulture, $"{artist} {number / 10}"),
        })
        .ToList();

    private static IEnumerable<IReadOnlyList<Track>> Mixes(IReadOnlyList<Track> tracks, AutoPlaylistRule rule, AutoPlaylistFacts facts) =>
        Enumerable.Range(0, Seeds).Select(seed => Evaluate(tracks, rule with { Order = AutoPlaylistOrder.Mix }, facts, seed));

    private static IReadOnlyList<Track> Evaluate(IReadOnlyList<Track> tracks, AutoPlaylistRule rule, AutoPlaylistFacts facts, int seed) =>
        AutoPlaylist.Evaluate(rule, tracks, facts, new Random(seed));
}
