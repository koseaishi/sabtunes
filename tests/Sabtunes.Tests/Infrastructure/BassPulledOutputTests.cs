using Sabtunes.Core.Application.Playback;
using Sabtunes.Infrastructure.Audio;
using Sabtunes.Infrastructure.Audio.Output;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// What an exclusive or ASIO device gets, sample by sample.
/// </summary>
[Collection(BassTests.Name)]
public sealed class BassPulledOutputTests : IDisposable
{
    private const int SampleRate = 44100;
    private const int FullScale = 1 << 23;
    private const int BlockSize = 4096;
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(5);
    private static readonly OutputChoice Exclusive = new() { Kind = OutputKind.Exclusive };

    private readonly TemporaryDirectory _directory = new();
    private readonly HeldBackContext _uiThread = new();
    private readonly BassTestEngine _bass;

    public BassPulledOutputTests()
    {
        _bass = new BassTestEngine(_uiThread);
        Engine.UseOutput(Exclusive);
    }

    private BassAudioEngine Engine => _bass.Engine;

    private CapturingDevice Device => _bass.Outputs.Devices[^1];

    public void Dispose()
    {
        _bass.Dispose();
        _directory.Dispose();
    }

    [Theory]
    [InlineData(480)]
    [InlineData(4096)]
    [InlineData(20000)]
    public async Task TwoTracks_AreJoinedWithoutChangingASingleSample(int blockSize)
    {
        const int FirstLength = 7001;
        var music = Noise(16000);
        await PlayAsync(Open("first.wav", music.Take(FirstLength)));
        Assert.True(Engine.TryQueueNext(Open("second.wav", music.Skip(FirstLength))));

        var heard = Device.Capture(music.Length, blockSize);

        Assert.Equal(music, ToWhole(heard));
    }

    [Fact]
    public async Task Volume_BackAtFull_LeavesTheSamplesAlone()
    {
        var music = Noise(20000);
        Engine.Volume = 0.5;
        await PlayAsync(Open("song.wav", music));
        var quiet = Device.Capture(BlockSize, BlockSize);

        Engine.Volume = 1;
        Device.Capture(BlockSize, BlockSize);

        Assert.Equal(music[100] / 2.0 / FullScale, quiet[100], tolerance: 0.0001);
        Assert.Equal(music.Skip(2 * BlockSize).Take(BlockSize), ToWhole(Device.Capture(BlockSize, BlockSize)));
    }

    [Fact]
    public async Task Pause_FadesOutThenStops_AndResumeGoesOn()
    {
        await PlayAsync(Open("steady.wav", Enumerable.Repeat(FullScale / 2, SampleRate)));
        Device.Capture(BlockSize, BlockSize);

        Engine.Pause();
        Assert.True(Device.IsRunning);
        var fade = Device.Capture(BlockSize, 441);

        Assert.InRange(fade.Zip(fade.Skip(1), (one, next) => Math.Abs(one - next)).Max(), 0, 0.001);
        Assert.Equal(0, fade[^1]);
        await WaitUntilAsync(() => !Device.IsRunning);

        Engine.Resume();

        Assert.True(Device.IsRunning);
        Assert.Equal(0.5f, Device.Capture(BlockSize, BlockSize)[^1]);
    }

    [Fact]
    public async Task Resume_WhileStillFadingOut_KeepsTheDeviceRunning()
    {
        await PlayAsync(Open("song.wav", Noise(SampleRate)));

        Engine.Pause();
        Engine.Resume();
        await Task.Delay(TimeSpan.FromMilliseconds(150));

        Assert.True(Device.IsRunning);
        Assert.Equal(PlayerState.Playing, Engine.State);
    }

    [Fact]
    public async Task Seek_AfterTheNextTrackStarted_PlaysTheRestAndThenTheNextFromItsStart()
    {
        const int Length = 8820;
        var music = Noise(2 * Length);
        await PlayAsync(Open("first.wav", music.Take(Length)));
        Engine.TryQueueNext(Open("second.wav", music.Skip(Length)));
        Device.Capture(Length + 1000, 441);

        // The second is being mixed, but the engine has not come to hear of the first one's end.
        Assert.True(Engine.HasCurrentRunOut);
        Engine.Seek(TimeSpan.FromMilliseconds(100));
        _uiThread.RunWaiting();

        Assert.Equal(TimeSpan.FromMilliseconds(100), Engine.Position);
        Assert.Equal(music.Skip(4410), ToWhole(Device.Capture((2 * Length) - 4410, 441)));
    }

    [Fact]
    public async Task TryQueueNext_AnotherSampleRate_IsRefused_AndPlayOpensTheDeviceAgain()
    {
        await PlayAsync(Open("cd.wav", Noise(SampleRate)));
        var first = Device;

        Assert.False(Engine.TryQueueNext(Open("studio.wav", Noise(100), 96000)));
        await PlayAsync(Open("studio.wav", Noise(96000), 96000));

        Assert.True(first.IsDisposed);
        Assert.Equal(96000, Device.SampleRate);
    }

    [Fact]
    public async Task Play_UnsupportedRate_UsesOneThatConvertsBest_AndSaysSo()
    {
        await PlayAsync(Open("half.wav", Noise(SampleRate), 22050));

        Assert.Equal(44100, Device.SampleRate);
        Assert.Equal([SignalChange.Resampled], Engine.Signal!.GetChanges(volume: 1));
    }

    [Fact]
    public async Task Signal_SameFormat_HasNoChanges()
    {
        await PlayAsync(Open("song.wav", Noise(SampleRate)));

        var signal = Engine.Signal!;

        Assert.Equal((SampleRate, 24, 2), (signal.SourceSampleRate, signal.SourceBits, signal.SourceChannels));
        Assert.Equal((SampleRate, 24), (signal.OutputSampleRate, signal.OutputBits));
        Assert.Empty(signal.GetChanges(volume: 1));
    }

    [Fact]
    public async Task ChangeGain_ReachesThePlayingTrack()
    {
        await PlayAsync(Open("steady.wav", Enumerable.Repeat(FullScale / 2, SampleRate)));
        Device.Capture(BlockSize, BlockSize);

        Engine.ChangeGain(currentDb: -20, nextDb: 0);

        Assert.Equal(0.05, Device.Capture(2 * BlockSize, BlockSize)[^1], tolerance: 0.0001);
        Assert.Equal(-20, Engine.Signal!.GainDb);
    }

    [Fact]
    public async Task DeviceGone_GoesSilentAtOnce_AndTellsWhatToGoOnWith()
    {
        OutputInterruptedEventArgs? lost = null;
        Engine.OutputInterrupted += (_, e) => lost = e;
        await PlayAsync(Open("song.wav", Noise(SampleRate)));
        Device.Capture(SampleRate / 2, BlockSize);

        _bass.Watcher.Report(DeviceNoticeKind.Gone, "another");
        Assert.True(Device.IsRunning);
        _bass.Watcher.Report(DeviceNoticeKind.Gone, Device.EndpointId);

        Assert.False(Device.IsRunning);
        _uiThread.RunWaiting();
        Assert.Equal(OutputInterruption.DeviceLost, lost?.Interruption);
        Assert.Equal(0.5, Engine.Position.TotalSeconds, tolerance: 0.1);
    }

    [Fact]
    public async Task DeviceGone_BetweenTwoTracks_IsStillReported()
    {
        OutputInterruptedEventArgs? lost = null;
        Engine.OutputInterrupted += (_, e) => lost = e;
        await PlayAsync(Open("song.wav", Noise(BlockSize)));
        Device.Capture(4 * BlockSize, BlockSize);
        await WaitUntilAsync(() => Engine.State == PlayerState.Stopped);

        _bass.Watcher.Report(DeviceNoticeKind.Gone, Device.EndpointId);

        _uiThread.RunWaiting();
        Assert.Equal(OutputInterruption.DeviceLost, lost?.Interruption);
    }

    [Fact]
    public async Task DeviceGone_WhileItOpensAtAnotherRate_IsStillReported()
    {
        OutputInterruptedEventArgs? lost = null;
        Engine.OutputInterrupted += (_, e) => lost = e;
        await PlayAsync(Open("cd.wav", Noise(SampleRate)));

        var opening = Engine.PlayAsync(Open("studio.wav", Noise(96000), 96000), TimeSpan.Zero);
        _bass.Watcher.Report(DeviceNoticeKind.Gone, Device.EndpointId);
        _uiThread.RunWaiting();
        await opening;

        Assert.Equal(OutputInterruption.DeviceLost, lost?.Interruption);
    }

    [Fact]
    public async Task Resume_DeviceDoesNotGoOn_AsksToOpenAgain()
    {
        OutputInterruptedEventArgs? asked = null;
        Engine.OutputInterrupted += (_, e) => asked = e;
        await PlayAsync(Open("song.wav", Noise(SampleRate)));
        Engine.Pause();
        await WaitUntilAsync(() => !Device.IsRunning);
        Device.IsInvalidated = true;

        Engine.Resume();

        _uiThread.RunWaiting();
        Assert.Equal(OutputInterruption.ReopenNeeded, asked?.Interruption);
    }

    [Fact]
    public async Task WindowsPlaysElsewhere_AsksToOpenAgain()
    {
        OutputInterruptedEventArgs? moved = null;
        Engine.OutputInterrupted += (_, e) => moved = e;
        await PlayAsync(Open("song.wav", Noise(SampleRate)));

        _bass.Watcher.Report(DeviceNoticeKind.BecameDefault, "another");

        await WaitUntilAsync(() => moved is not null);
        Assert.Equal(OutputInterruption.DeviceMoved, moved?.Interruption);
    }

    [Fact]
    public async Task DriverAsks_AsksToOpenAgain()
    {
        OutputInterruptedEventArgs? asked = null;
        Engine.OutputInterrupted += (_, e) => asked = e;
        await PlayAsync(Open("song.wav", Noise(SampleRate)));

        Device.AskToReopen();

        await WaitUntilAsync(() => asked is not null);
        Assert.Equal(OutputInterruption.ReopenNeeded, asked?.Interruption);
    }

    [Fact]
    public async Task Stop_LetsOtherAppsHaveTheDevice()
    {
        await PlayAsync(Open("song.wav", Noise(SampleRate)));

        Engine.Stop();

        await WaitUntilAsync(() => Device.IsDisposed);
        Assert.Equal(PlayerState.Stopped, Engine.State);
        Assert.Null(Engine.Signal);
    }

    [Fact]
    public async Task Play_DeviceDoesNotOpen_SaysWhy()
    {
        _bass.Outputs.Problem = new OutputProblem(OutputProblemKind.Busy, "Capture");

        var outcome = await Engine.PlayAsync(Open("song.wav", Noise(SampleRate)), TimeSpan.Zero);

        Assert.Equal(PlayOutcome.OutputFailed, outcome);
        Assert.Equal(OutputProblemKind.Busy, Engine.OutputProblem?.Kind);
        Assert.Equal(PlayerState.Stopped, Engine.State);
    }

    [Fact]
    public async Task Play_ReplacedWhileTheDeviceOpens_GivesUp()
    {
        var first = Engine.PlayAsync(Open("first.wav", Noise(SampleRate)), TimeSpan.Zero);
        Engine.UseOutput(Exclusive);

        Assert.Equal(PlayOutcome.Superseded, await first);
        await WaitUntilAsync(() => _bass.Outputs.Devices.All(device => device.IsDisposed));
        Assert.Equal(PlayerState.Stopped, Engine.State);
    }

    private static int[] Noise(int length)
    {
        var random = new Random(1);
        return Enumerable.Range(0, length).Select(_ => random.Next(-FullScale, FullScale)).ToArray();
    }

    private static IEnumerable<int> ToWhole(IEnumerable<float> samples) => samples.Select(sample => (int)(sample * (double)FullScale));

    private async Task PlayAsync(IAudioTrack track) =>
        Assert.Equal(PlayOutcome.Started, await Engine.PlayAsync(track, TimeSpan.Zero));

    private IAudioTrack Open(string name, IEnumerable<int> samples, int sampleRate = SampleRate)
    {
        var path = WavFile.Write(Path.Join(_directory.Path, name), sampleRate, samples.ToArray());
        Assert.True(Engine.TryOpen(path, 0, out var track, out var error), error);
        return track;
    }

    private async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + EventTimeout;
        while (true)
        {
            _uiThread.RunWaiting();
            if (condition())
            {
                return;
            }

            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for the engine.");
            await Task.Delay(5);
        }
    }
}
