using Sabtunes.Core.Application.Playback;
using Sabtunes.Infrastructure.Audio;

namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// Runs real BASS on its silent "no sound" device: playback advances in real time but nothing is heard.
/// </summary>
[Collection(BassTests.Name)]
public sealed class BassAudioEngineTests : IDisposable
{
    private const int SampleRate = 44100;
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(5);

    private readonly TemporaryDirectory _directory = new();
    private readonly BassTestEngine _bass = new();
    private readonly BassAudioEngine _engine;

    public BassAudioEngineTests() => _engine = _bass.Engine;

    public void Dispose()
    {
        _bass.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public void TryOpen_MissingFile_ReportsError()
    {
        var opened = _engine.TryOpen(Path.Join(_directory.Path, "missing.wav"), 0, out _, out var error);

        Assert.False(opened);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void TryOpen_Wav_ReportsDuration()
    {
        var path = WriteSineWav("one.wav", TimeSpan.FromSeconds(1));

        Assert.True(_engine.TryOpen(path, 0, out var track, out _));
        using (track)
        {
            Assert.Equal(1, track.Duration.TotalSeconds, precision: 2);
        }
    }

    [Fact]
    public async Task QueuedTrack_StartsWhenCurrentEnds_ThenPlaybackEnds()
    {
        var advanced = new TaskCompletionSource<IAudioTrack>();
        var ended = new TaskCompletionSource();
        _engine.TrackAdvanced += (_, e) => advanced.TrySetResult(e.Track);
        _engine.PlaybackEnded += (_, _) => ended.TrySetResult();

        Assert.True(_engine.TryOpen(WriteSineWav("first.wav", TimeSpan.FromMilliseconds(600)), 0, out var first, out _));
        Assert.True(_engine.TryOpen(WriteSineWav("second.wav", TimeSpan.FromMilliseconds(600)), 0, out var second, out _));

        Assert.Equal(PlayOutcome.Started, await _engine.PlayAsync(first, TimeSpan.Zero));
        Assert.True(_engine.TryQueueNext(second));
        Assert.Equal(PlayerState.Playing, _engine.State);

        Assert.Same(second, await advanced.Task.WaitAsync(EventTimeout));
        Assert.Equal(PlayerState.Playing, _engine.State);

        await ended.Task.WaitAsync(EventTimeout);
        Assert.Equal(PlayerState.Stopped, _engine.State);
    }

    [Fact]
    public async Task TryQueueNext_AfterCurrentRanOut_StartsImmediately()
    {
        var advanced = new TaskCompletionSource<IAudioTrack>();
        _engine.TrackAdvanced += (_, e) => advanced.TrySetResult(e.Track);
        Assert.True(_engine.TryOpen(WriteSineWav("short.wav", TimeSpan.FromMilliseconds(300)), 0, out var first, out _));
        Assert.True(_engine.TryOpen(WriteSineWav("late.wav", TimeSpan.FromSeconds(2)), 0, out var late, out _));
        await _engine.PlayAsync(first, TimeSpan.Zero);

        // The track's data is used up but its end is not heard yet: the "last half-second" window.
        await WaitUntilAsync(() => _engine.HasCurrentRunOut);
        Assert.True(_engine.TryQueueNext(late));

        Assert.True(_engine.HasCurrentRunOut);
        Assert.Same(late, await advanced.Task.WaitAsync(EventTimeout));
    }

    [Fact]
    public async Task ClearNext_AfterHandoffStarted_ReturnsFalseAndTrackStillAdvances()
    {
        var advanced = new TaskCompletionSource<IAudioTrack>();
        _engine.TrackAdvanced += (_, e) => advanced.TrySetResult(e.Track);
        Assert.True(_engine.TryOpen(WriteSineWav("first.wav", TimeSpan.FromMilliseconds(300)), 0, out var first, out _));
        Assert.True(_engine.TryOpen(WriteSineWav("second.wav", TimeSpan.FromSeconds(2)), 0, out var second, out _));
        await _engine.PlayAsync(first, TimeSpan.Zero);
        _engine.TryQueueNext(second);

        await WaitUntilAsync(() => _engine.HasCurrentRunOut);

        Assert.False(_engine.ClearNext());
        Assert.Same(second, await advanced.Task.WaitAsync(EventTimeout));
    }

    [Fact]
    public async Task Seek_AfterHandoffStarted_ReturnsNextTrackToWaiting()
    {
        var advanced = new TaskCompletionSource<IAudioTrack>();
        _engine.TrackAdvanced += (_, e) => advanced.TrySetResult(e.Track);
        Assert.True(_engine.TryOpen(WriteSineWav("first.wav", TimeSpan.FromMilliseconds(1500)), 0, out var first, out _));
        Assert.True(_engine.TryOpen(WriteSineWav("second.wav", TimeSpan.FromSeconds(2)), 0, out var second, out _));
        await _engine.PlayAsync(first, TimeSpan.Zero);
        _engine.TryQueueNext(second);
        await WaitUntilAsync(() => _engine.HasCurrentRunOut);

        _engine.Seek(TimeSpan.Zero);

        Assert.False(_engine.HasCurrentRunOut);
        Assert.Same(second, await advanced.Task.WaitAsync(EventTimeout));
    }

    [Fact]
    public async Task Seek_IntoLastMomentsAfterHandoffStarted_StillHandsOver()
    {
        var advanced = new TaskCompletionSource<IAudioTrack>();
        _engine.TrackAdvanced += (_, e) => advanced.TrySetResult(e.Track);
        Assert.True(_engine.TryOpen(WriteSineWav("first.wav", TimeSpan.FromMilliseconds(300)), 0, out var first, out _));
        Assert.True(_engine.TryOpen(WriteSineWav("second.wav", TimeSpan.FromSeconds(2)), 0, out var second, out _));
        await _engine.PlayAsync(first, TimeSpan.Zero);
        _engine.TryQueueNext(second);
        await WaitUntilAsync(() => _engine.HasCurrentRunOut);

        _engine.Seek(TimeSpan.Zero);

        // The 300 ms track is shorter than the playback buffer, so it runs out again during the seek itself:
        // the worst case for handing over to the waiting track.
        Assert.Same(second, await advanced.Task.WaitAsync(EventTimeout));
        Assert.Equal(PlayerState.Playing, _engine.State);
    }

    [Fact]
    public async Task ClearNext_BeforeHandoff_EndsAfterCurrentTrack()
    {
        var ended = new TaskCompletionSource();
        var advanced = false;
        _engine.TrackAdvanced += (_, _) => advanced = true;
        _engine.PlaybackEnded += (_, _) => ended.TrySetResult();

        Assert.True(_engine.TryOpen(WriteSineWav("first.wav", TimeSpan.FromMilliseconds(800)), 0, out var first, out _));
        Assert.True(_engine.TryOpen(WriteSineWav("second.wav", TimeSpan.FromMilliseconds(800)), 0, out var second, out _));
        await _engine.PlayAsync(first, TimeSpan.Zero);
        _engine.TryQueueNext(second);

        Assert.True(_engine.ClearNext());

        await ended.Task.WaitAsync(EventTimeout);
        Assert.False(advanced);
    }

    [Fact]
    public async Task Seek_NearTheEnd_StillEndsNormally()
    {
        var ended = new TaskCompletionSource();
        _engine.PlaybackEnded += (_, _) => ended.TrySetResult();
        Assert.True(_engine.TryOpen(WriteSineWav("long.wav", TimeSpan.FromSeconds(30)), 0, out var track, out _));
        await _engine.PlayAsync(track, TimeSpan.Zero);

        _engine.Seek(TimeSpan.FromSeconds(29));

        await ended.Task.WaitAsync(EventTimeout);
        Assert.Equal(PlayerState.Stopped, _engine.State);
    }

    [Fact]
    public async Task Position_AdvancesWhilePlaying()
    {
        Assert.True(_engine.TryOpen(WriteSineWav("long.wav", TimeSpan.FromSeconds(3)), 0, out var track, out _));

        await _engine.PlayAsync(track, TimeSpan.Zero);
        await Task.Delay(TimeSpan.FromMilliseconds(700));

        Assert.True(_engine.Position > TimeSpan.Zero);
        Assert.Equal(3, _engine.Duration.TotalSeconds, precision: 1);
    }

    [Fact]
    public async Task GetLevel_FollowsTheMusicNotTheVolume_AndIsSilentWhenPaused()
    {
        const double SinePeak = 0.2;
        _engine.Volume = 0.1;
        Assert.Equal(default, _engine.GetLevel());
        Assert.True(_engine.TryOpen(WriteSineWav("level.wav", TimeSpan.FromSeconds(3)), 0, out var track, out _));

        await _engine.PlayAsync(track, TimeSpan.Zero);
        await WaitUntilAsync(() => _engine.GetLevel().Left > SinePeak / 2);

        var level = _engine.GetLevel();
        Assert.Equal(SinePeak, level.Left, tolerance: 0.02);
        Assert.Equal(SinePeak, level.Right, tolerance: 0.02);

        _engine.Pause();
        Assert.Equal(default, _engine.GetLevel());
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + EventTimeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for the engine.");
            await Task.Delay(5);
        }
    }

    private string WriteSineWav(string fileName, TimeSpan length)
    {
        const short Channels = 2;
        const short BitsPerSample = 16;
        const double FrequencyHz = 440;
        const double Amplitude = 0.2;

        var frames = (int)(SampleRate * length.TotalSeconds);
        var dataBytes = frames * Channels * (BitsPerSample / 8);
        var path = Path.Join(_directory.Path, fileName);

        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(Channels);
        writer.Write(SampleRate);
        writer.Write(SampleRate * Channels * (BitsPerSample / 8));
        writer.Write((short)(Channels * (BitsPerSample / 8)));
        writer.Write(BitsPerSample);
        writer.Write("data"u8);
        writer.Write(dataBytes);

        for (var frame = 0; frame < frames; frame++)
        {
            var sample = (short)(Math.Sin(2 * Math.PI * FrequencyHz * frame / SampleRate) * Amplitude * short.MaxValue);
            writer.Write(sample);
            writer.Write(sample);
        }

        return path;
    }
}
