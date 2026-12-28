using Sabtunes.Core.Application.Playlists;
using Sabtunes.Core.Application.Tagging;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Core.Tagging;

public sealed class SongTagsTests
{
    private const string First = @"C:\M\0.flac";

    private static readonly SongTag[] Known =
    [
        new(SongTagKind.Style, "Shoegaze"), new(SongTagKind.Style, "Noise"), new(SongTagKind.Mood, "relaxing"),
        new(SongTagKind.Mood, "corporate"), new(SongTagKind.Instrument, "acoustic guitar"),
    ];

    [Fact]
    public void Of_ListsWhatFitsWellEnough_StylesFirst()
    {
        var tags = Create([0.2f, 0.1f, 0.4f, 0.9f, 0.5f]);

        Assert.Equal(["Shoegaze", "relaxing", "acoustic guitar"], tags.Of(@"c:\m\0.FLAC"));
        Assert.Empty(tags.Of(@"C:\M\5.flac"));
        Assert.Empty(tags.Of("unknown"));
    }

    [Fact]
    public void Of_TheUserHasTheLastWord()
    {
        var tags = Create([0.2f, 0, 0, 0, 0], new SongTagEdit(First, "shoegaze", false), new SongTagEdit(First, "Study", true));

        Assert.Equal(["Study"], tags.Of(First));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("guitar", true)]
    [InlineData("shoe gaze, Guitar", true)]
    [InlineData("guitar, piano", false)]
    public void Having_NeedsEveryTag(string wanted, bool expected) =>
        Assert.Equal(expected, Create([0.9f, 0, 0, 0, 0.9f]).Having(wanted)(First));

    [Fact]
    public void Having_CountsWhatTheUserChanged()
    {
        var tags = Create([0.9f, 0, 0, 0, 0.9f], new SongTagEdit(First, "Study", true), new SongTagEdit(First, "Shoegaze", false));

        Assert.True(tags.Having("study, guitar")(First));
        Assert.False(tags.Having("shoegaze")(First));
        Assert.False(tags.Having("guitar")("unknown"));
    }

    [Fact]
    public void Mood_IsTheBestFifthWithoutNoise()
    {
        var tracks = Enumerable.Range(0, 50).Select(number => TestTracks.Create(PathOf(number)) with { Artist = $"Artist {number}" }).ToList();
        var scores = tracks.Select((track, number) => (track, number)).ToDictionary(
            song => song.track.Path, song => ToHalf([0, song.number == 49 ? 0.5f : 0, song.number * 0.01f, 0, 0]));
        var facts = new AutoPlaylistFacts
        {
            NowUtc = DateTime.UnixEpoch,
            Tags = new SongTags(Known, scores, [new SongTagEdit(PathOf(48), "relaxing", false), new SongTagEdit(PathOf(0), "calm", true)]),
        };

        var chill = AutoPlaylist.Evaluate(new AutoPlaylistRule { Mood = SongMood.Chill }, tracks, facts, new Random(1));

        Assert.Equal([0, .. Enumerable.Range(40, 8)], chill.Select(track => tracks.IndexOf(track)).Order());
    }

    private static string PathOf(int number) => $@"C:\M\{number}.flac";

    private static Half[] ToHalf(IEnumerable<float> scores) => scores.Select(score => (Half)score).ToArray();

    // The scores are those of the first of 30 songs. Nothing was heard in the others.
    private static SongTags Create(float[] scores, params SongTagEdit[] edits) => new(
        Known,
        Enumerable.Range(0, 30).ToDictionary(PathOf, number => ToHalf(number == 0 ? scores : new float[Known.Length])),
        edits);
}
