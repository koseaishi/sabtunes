using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Application.Tagging;
using Sabtunes.Core.Domain;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Sound;

public sealed class SongSoundTests : IDisposable
{
    private const string Song = @"C:\M\song.flac";
    private const double Seconds = 60;

    private readonly FakeAudioDecoder _decoder = new();
    private readonly InMemorySongSounds _sounds = new();
    private readonly SongSoundService _service;

    public SongSoundTests() =>
        _service = new SongSoundService(_decoder, _sounds, new FakeTagModel(), InMemorySongTagEdits.CreateService(), TestPreferences.Create(), NullLogger<SongSoundService>.Instance);

    public void Dispose() => _service.Dispose();

    [Fact]
    public async Task Listening_OnlyStartsByItselfWhenWanted_AndFollowsTheSwitch()
    {
        _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(3, 440);
        _sounds.Files.Add(new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch)));
        var preferences = TestPreferences.Create();
        using var service = new SongSoundService(
            _decoder, _sounds, new FakeTagModel(), InMemorySongTagEdits.CreateService(), preferences, NullLogger<SongSoundService>.Instance);
        var running = service.StartAsync();

        service.LookForNewSongs();
        await Task.Delay(200);
        Assert.Equal(1, service.CountMissing());

        await preferences.ChangeAsync(current => current with { FindsMoods = true });
        for (var attempt = 0; attempt < 1000 && service.CountMissing() > 0; attempt++)
        {
            await Task.Delay(10);
        }

        Assert.Equal(0, service.CountMissing());
        service.Dispose();
        await running;
    }

    [Fact]
    public void LouderSong_IsLouder() => Assert.True(
        Measure(FakeAudioDecoder.FakeSong.Tone(Seconds, 440, 0.5)).Loudness > Measure(FakeAudioDecoder.FakeSong.Tone(Seconds, 440, 0.1)).Loudness + 10);

    [Fact]
    public void HigherSong_IsBrighter() => Assert.True(
        Measure(FakeAudioDecoder.FakeSong.Tone(Seconds, 4000)).Brightness > Measure(FakeAudioDecoder.FakeSong.Tone(Seconds, 200)).Brightness + 2);

    [Fact]
    public void Beats_HaveMorePulseThanAHeldNote() => Assert.True(
        Measure(Notes(time => time % 0.5 < 0.1 ? 1 : 0, 440)).Pulse > Measure(FakeAudioDecoder.FakeSong.Tone(Seconds, 440)).Pulse + 1);

    [Fact]
    public void Chords_MajorAndMinorAreToldApart()
    {
        Assert.True(Measure(Notes(_ => 1, 261.63, 329.63, 392.00)).Major > 0);
        Assert.True(Measure(Notes(_ => 1, 261.63, 311.13, 392.00)).Major < 0);
    }

    [Fact]
    public void ShortSong_IsMeasuredToo() => Assert.InRange(Measure(FakeAudioDecoder.FakeSong.Tone(3, 440)).Loudness, -20, 5);

    [Theory]
    [InlineData(44100)]
    [InlineData(96000)]
    [InlineData(192000)]
    public void SampleRate_DoesNotChangeTheKeyOrTheBeat(int sampleRate)
    {
        var minor = Measure(Notes(_ => 1, 261.63, 311.13, 392.00) with { SampleRate = sampleRate });
        var beat = Measure(Notes(time => time % 0.5 < 0.1 ? 1 : 0, 440) with { SampleRate = sampleRate });
        var usualBeat = Measure(Notes(time => time % 0.5 < 0.1 ? 1 : 0, 440));

        Assert.True(minor.Major < -0.1);
        Assert.InRange(beat.Pulse, usualBeat.Pulse * 0.8, usualBeat.Pulse * 1.2);
        Assert.InRange(beat.Brightness, usualBeat.Brightness - 0.3, usualBeat.Brightness + 0.3);
    }

    [Fact]
    public void MeasureMissing_MeasuresEachVersionOnce()
    {
        var file = new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch));
        _sounds.Files.Add(file);
        _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(Seconds, 440);

        _service.MeasureMissing(CancellationToken.None);
        _service.MeasureMissing(CancellationToken.None);
        Assert.Equal(1, _decoder.OpenCount);

        _sounds.Files[0] = file with { Stamp = new FileStamp(2, DateTime.UnixEpoch) };
        _service.MeasureMissing(CancellationToken.None);
        Assert.Equal(2, _decoder.OpenCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeasureMissing_DriveWasUnplugged_TriesAgainAfterTheNextStart(bool stopsWhileReading)
    {
        _sounds.Files.Add(new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch)));
        if (stopsWhileReading)
        {
            _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(Seconds, 440) with { HasFailed = true };
        }

        _service.MeasureMissing(CancellationToken.None);
        _service.MeasureMissing(CancellationToken.None);
        Assert.Equal(1, _decoder.OpenCount);
        Assert.Empty(_sounds.GetSounds());

        _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(Seconds, 440);
        using var next = new SongSoundService(_decoder, _sounds, new FakeTagModel(), InMemorySongTagEdits.CreateService(), TestPreferences.Create(), NullLogger<SongSoundService>.Instance);
        next.MeasureMissing(CancellationToken.None);

        Assert.Single(_sounds.GetSounds());
    }

    [Fact]
    public void MeasureMissing_ModelComesLater_SongsAreHeardAgainOnce()
    {
        _sounds.Files.Add(new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch)));
        _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(Seconds, 440);
        _service.MeasureMissing(CancellationToken.None);
        var model = new FakeTagModel(new SongTag(SongTagKind.Style, "Drone")) { Scores = [0.75f] };
        using var tags = new SongTagService(model, _sounds, new InMemorySongTagEdits());
        Assert.Empty(tags.GetTags().Of(Song));
        using var service = new SongSoundService(_decoder, _sounds, model, tags, TestPreferences.Create(), NullLogger<SongSoundService>.Instance);

        service.MeasureMissing(CancellationToken.None);
        service.MeasureMissing(CancellationToken.None);

        Assert.Equal(2, _decoder.OpenCount);
        Assert.Equal(["Drone"], tags.GetTags().Of(Song));
    }

    [Fact]
    public void MeasureMissing_ModelFails_KeepsTheSoundAndTriesAgainAfterTheNextStart()
    {
        _sounds.Files.Add(new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch)));
        _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(Seconds, 440);
        var model = new FakeTagModel(new SongTag(SongTagKind.Style, "Drone")) { IsBroken = true };
        using var tags = new SongTagService(model, _sounds, new InMemorySongTagEdits());
        using var service = new SongSoundService(_decoder, _sounds, model, tags, TestPreferences.Create(), NullLogger<SongSoundService>.Instance);

        service.MeasureMissing(CancellationToken.None);
        service.MeasureMissing(CancellationToken.None);

        Assert.Equal(1, _decoder.OpenCount);
        Assert.Single(_sounds.GetSounds());
        Assert.Single(_sounds.GetUntagged());
    }

    [Fact]
    public void MeasureMissing_Cancelled_StoresNothingOfTheBatch()
    {
        using var stopping = new CancellationTokenSource();
        _sounds.Files.Add(new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch)));
        _decoder.Songs[Song] = new FakeAudioDecoder.FakeSong(Seconds, _ =>
        {
            stopping.Cancel();
            return (1, 1);
        });

        Assert.Throws<OperationCanceledException>(() => _service.MeasureMissing(stopping.Token));

        Assert.Single(_sounds.GetUnmeasured());
    }

    [Fact]
    public async Task ListenNow_StartsAtOnceAndTellsHowFarItIs()
    {
        _sounds.Files.AddRange(Enumerable.Range(0, 3).Select(number => new SongFile($"{number}", new FileStamp(1, DateTime.UnixEpoch))));
        foreach (var file in _sounds.Files)
        {
            _decoder.Songs[file.Path] = FakeAudioDecoder.FakeSong.Tone(Seconds, 440);
        }

        var seen = new ConcurrentQueue<ListeningProgress?>();
        _service.ProgressChanged += (_, _) => seen.Enqueue(_service.Progress);
        Assert.Equal(3, _service.CountMissing());
        var running = _service.StartAsync();

        _service.ListenNow();
        await WaitUntilAsync(() => seen.Contains(null));

        Assert.Contains(new ListeningProgress(3, 3), seen);
        Assert.Equal(0, _service.CountMissing());
        _service.Dispose();
        await running;
    }

    [Fact]
    public async Task ListenNow_IsOnlyForThisTime_UnlessListeningIsWanted()
    {
        _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(3, 440);
        _decoder.Songs["later"] = FakeAudioDecoder.FakeSong.Tone(3, 440);
        _sounds.Files.Add(new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch)));
        var running = _service.StartAsync();
        var hasEnded = false;
        _service.ProgressChanged += (_, _) => hasEnded |= _service.Progress is null;
        _service.ListenNow();
        await WaitUntilAsync(() => hasEnded);
        Assert.Equal(0, _service.CountMissing());

        _sounds.Files.Add(new SongFile("later", new FileStamp(1, DateTime.UnixEpoch)));
        _service.LookForNewSongs();
        await Task.Delay(200);
        Assert.Equal(1, _service.CountMissing());

        _service.ListenNow();
        await WaitUntilAsync(() => _service.CountMissing() == 0);
        _service.Dispose();
        await running;
    }

    [Fact]
    public async Task Pause_StopsTheRoundUntilListenNow()
    {
        using var reading = new ManualResetEventSlim();
        _sounds.Files.Add(new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch)));
        _decoder.Songs[Song] = new FakeAudioDecoder.FakeSong(Seconds, _ =>
        {
            reading.Set();
            Thread.SpinWait(100);
            return (1, 1);
        });
        var running = _service.StartAsync();
        _service.ListenNow();
        await WaitUntilAsync(() => reading.IsSet);

        _service.Pause();
        await WaitUntilAsync(() => _service.Progress is null);
        Assert.Equal(1, _service.CountMissing());

        _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(Seconds, 440);
        _service.ListenNow();
        await WaitUntilAsync(() => _service.CountMissing() == 0);
        _service.Dispose();
        await running;
    }

    [Fact]
    public void MeasureMissing_SilentSong_HasNoSound()
    {
        _sounds.Files.Add(new SongFile(Song, new FileStamp(1, DateTime.UnixEpoch)));
        _decoder.Songs[Song] = FakeAudioDecoder.FakeSong.Tone(Seconds, 440, 0);

        _service.MeasureMissing(CancellationToken.None);

        Assert.Empty(_sounds.GetSounds());
        Assert.Empty(_sounds.GetUnmeasured());
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!condition())
        {
            await Task.Delay(5, timeout.Token);
        }
    }

    private static FakeAudioDecoder.FakeSong Notes(Func<double, double> levelAt, params double[] frequencies) => new(Seconds, time =>
    {
        var sample = levelAt(time) * frequencies.Average(frequency => Math.Sin(2 * Math.PI * frequency * time));
        return (sample, sample);
    });

    private SongSound Measure(FakeAudioDecoder.FakeSong song)
    {
        _sounds.Files.Clear();
        _sounds.Files.Add(new SongFile(Song, new FileStamp(_decoder.OpenCount, DateTime.UnixEpoch)));
        _decoder.Songs[Song] = song;
        _service.MeasureMissing(CancellationToken.None);
        return _sounds.GetSounds()[Song];
    }
}
