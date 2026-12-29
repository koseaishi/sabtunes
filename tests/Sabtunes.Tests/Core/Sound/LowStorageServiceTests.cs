using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Tests.Fakes;
using static Sabtunes.Tests.Fakes.FakeAudioDecoder;

namespace Sabtunes.Tests.Core.Sound;

public sealed class LowStorageServiceTests : IDisposable
{
    private static readonly string[] Songs = ["a", "b", "c", "d"];

    private readonly FakeAudioEngine _engine = new();
    private readonly FakeAudioDecoder _decoder = new();
    private readonly FakeSoundGraphStore _store = new();
    private readonly PreferencesService _preferences = TestPreferences.Create();
    private readonly PlaybackService _playback;
    private readonly LowStorageService _lowStorage;

    public LowStorageServiceTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _lowStorage = new LowStorageService(_playback, _preferences, _store, NullLogger<LowStorageService>.Instance);
    }

    public void Dispose()
    {
        _lowStorage.Dispose();
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task TurnedOn_KeepsOnlyTheCurrentAndTheNextSong_AlsoAfterSkipping()
    {
        await MeasureAsync(Songs);
        await _playback.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        await Task.Delay(100);
        Assert.Equal("abcd", Stored());

        await _preferences.ChangeAsync(preferences => preferences with { SavesStorage = true });
        await WaitForAsync("ab");

        await MeasureAsync("c");
        await _playback.NextAsync();
        await WaitForAsync("bc");
    }

    [Fact]
    public async Task Starting_KeepsTheGraphsOfTheSongsThatComeBack()
    {
        await _preferences.ChangeAsync(preferences => preferences with { SavesStorage = true });
        await MeasureAsync("a", "b", "d");

        await _playback.SetRepeatAsync(RepeatMode.All);
        await Task.Delay(100);
        Assert.Equal("abd", Stored());

        await _playback.PlayAsync(TestTracks.Many("a", "b", "c"), 0);
        await WaitForAsync("ab");
        await Task.Delay(100);
        Assert.Equal("ab", Stored());
    }

    private async Task MeasureAsync(params string[] paths)
    {
        var analysis = new SoundAnalysisService(_decoder, _store, NullLogger<SoundAnalysisService>.Instance);
        foreach (var path in paths)
        {
            _decoder.Songs[path] = FakeSong.Tone(0.1, 440);
            await analysis.PrepareAsync(path, CancellationToken.None);
        }
    }

    private string Stored() => string.Concat(Songs.Where(_store.Contains));

    private async Task WaitForAsync(string expected)
    {
        for (var attempt = 0; attempt < 500 && Stored() != expected; attempt++)
        {
            await Task.Delay(10);
        }

        Assert.Equal(expected, Stored());
    }
}
