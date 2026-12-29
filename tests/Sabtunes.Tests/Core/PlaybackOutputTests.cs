using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

/// <summary>
/// What the queue does when the device fails, is unplugged, or has to be opened again.
/// </summary>
public sealed class PlaybackOutputTests : IDisposable
{
    private static readonly OutputProblem Busy = new(OutputProblemKind.Busy, "Speakers");

    private readonly FakeAudioEngine _engine = new();
    private readonly PlaybackService _service;

    public PlaybackOutputTests() =>
        _service = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);

    public void Dispose()
    {
        _service.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task Play_DeviceFails_StaysAtTheTrackInsteadOfSkippingThroughTheQueue()
    {
        _engine.OutputProblem = Busy;

        await _service.PlayAsync(TestTracks.Many("a", "b", "c"), 1);

        Assert.Equal("b", _service.CurrentTrack?.Path);
        Assert.Equal(PlayerState.Stopped, _service.State);
        Assert.False(_service.IsStarting);
        Assert.Equal(Busy, _service.OutputProblem);
    }

    [Fact]
    public async Task TogglePause_AfterTheDeviceFailed_TriesTheSameTrackAgain()
    {
        _engine.OutputProblem = Busy;
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);
        _engine.OutputProblem = null;

        await _service.TogglePauseAsync();

        Assert.Equal(["a"], _engine.Played.Select(track => track.Path));
        Assert.Equal("b", _engine.QueuedNext?.Path);
        Assert.Null(_service.OutputProblem);
    }

    [Fact]
    public async Task DeviceLost_PausesWhereItWas_AndPlayGoesOnFromThere()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);
        _engine.Position = TimeSpan.FromSeconds(42);

        await _service.HandleOutputInterruptedAsync(new(OutputInterruption.DeviceLost, "Headphones"));

        Assert.Equal(PlayerState.Stopped, _service.State);
        Assert.Equal(TimeSpan.FromSeconds(42), _service.Position);
        Assert.Equal(new OutputProblem(OutputProblemKind.Removed, "Headphones"), _service.OutputProblem);
        Assert.Single(_engine.Played);

        await _service.TogglePauseAsync();

        Assert.Equal(["a", "a"], _engine.Played.Select(track => track.Path));
        Assert.Equal(TimeSpan.FromSeconds(42), _engine.LastStartAt);
        Assert.Null(_service.OutputProblem);
    }

    [Fact]
    public async Task DeviceLost_WhileAnotherTrackOpens_DoesNotPlayItByItself()
    {
        await _service.PlayAsync(TestTracks.Many("a", "slow"), 0);
        _engine.SlowPaths.Add("slow");
        var skipping = _service.NextAsync();

        await _service.HandleOutputInterruptedAsync(new(OutputInterruption.DeviceLost, "Headphones"));
        _engine.ReleaseOpens();
        await skipping;

        Assert.Equal(["a"], _engine.Played.Select(track => track.Path));
        Assert.Equal("slow", _service.CurrentTrack?.Path);
        Assert.Equal(PlayerState.Stopped, _service.State);
    }

    [Fact]
    public async Task ReopenNeeded_WhilePlaying_GoesOnAtTheSamePosition()
    {
        await _service.PlayAsync(TestTracks.Many("a", "b"), 0);
        _engine.Position = TimeSpan.FromSeconds(42);

        await _service.HandleOutputInterruptedAsync(new(OutputInterruption.ReopenNeeded, "Speakers"));

        Assert.Equal(1, _engine.OutputUses);
        Assert.Equal(["a", "a"], _engine.Played.Select(track => track.Path));
        Assert.Equal(TimeSpan.FromSeconds(42), _engine.LastStartAt);
        Assert.Null(_service.OutputProblem);
    }

    [Fact]
    public async Task DeviceLost_WhileTheNextDeviceOpens_WaitsForPlay()
    {
        _engine.IsSlowToStart = true;
        var starting = _service.PlayAsync(TestTracks.Many("a"), 0);
        await _engine.WaitForOpeningAsync();

        await _service.HandleOutputInterruptedAsync(new(OutputInterruption.DeviceLost, "Headphones"));
        _engine.FinishOpening();
        await starting;

        Assert.Empty(_engine.Played);
        Assert.False(_service.IsStarting);
        Assert.Equal(OutputProblemKind.Removed, _service.OutputProblem?.Kind);
    }

    [Fact]
    public async Task DeviceLost_WhenNothingPlays_IsNoNews()
    {
        _service.Restore(TestTracks.Many("a"), 0, TimeSpan.FromSeconds(42), new HashSet<int>());

        await _service.HandleOutputInterruptedAsync(new(OutputInterruption.DeviceLost, "Headphones"));

        Assert.Null(_service.OutputProblem);
        Assert.Equal(TimeSpan.FromSeconds(42), _service.Position);
    }

    [Fact]
    public async Task DeviceMoved_GoesOnThere_ButWaitsAtAFixedFullVolume()
    {
        await _service.PlayAsync(TestTracks.Many("a"), 0);
        await _service.HandleOutputInterruptedAsync(new(OutputInterruption.DeviceMoved, "Speakers"));
        Assert.Equal(2, _engine.Played.Count);

        _service.Volume.IsFixed = true;
        await _service.HandleOutputInterruptedAsync(new(OutputInterruption.DeviceMoved, "Headphones"));

        Assert.Equal(2, _engine.Played.Count);
        Assert.Equal(PlayerState.Stopped, _service.State);
        Assert.Null(_service.OutputProblem);
    }

    [Fact]
    public async Task ChangeOutput_TwiceWhileOpening_KeepsThePosition()
    {
        await _service.PlayAsync(TestTracks.Many("a"), 0);
        _engine.Position = TimeSpan.FromMinutes(2);
        _engine.IsSlowToStart = true;

        var first = _service.ChangeOutputAsync(new OutputChoice { Kind = OutputKind.Exclusive });
        await _engine.WaitForOpeningAsync();
        Assert.Equal(TimeSpan.FromMinutes(2), _service.Position);
        _engine.IsSlowToStart = false;
        await _service.ChangeOutputAsync(new OutputChoice { Kind = OutputKind.Exclusive, DeviceId = "other" });
        await first;

        Assert.Equal(2, _engine.Played.Count);
        Assert.Equal(TimeSpan.FromMinutes(2), _engine.LastStartAt);
    }

    [Fact]
    public async Task Superseded_ByTheEngineItself_LeavesPlayUsable()
    {
        _engine.IsSlowToStart = true;
        var starting = _service.PlayAsync(TestTracks.Many("a"), 0);
        await _engine.WaitForOpeningAsync();

        _engine.Stop();
        await starting;
        Assert.False(_service.IsStarting);

        _engine.IsSlowToStart = false;
        await _service.TogglePauseAsync();
        Assert.Single(_engine.Played);
    }

    [Fact]
    public async Task TogglePause_WhileTheDeviceOpens_KeepsItFromPlaying()
    {
        _engine.IsSlowToStart = true;
        var starting = _service.PlayAsync(TestTracks.Many("a"), 0);
        await _engine.WaitForOpeningAsync();

        await _service.TogglePauseAsync();
        await starting;

        Assert.Empty(_engine.Played);
        Assert.False(_service.IsStarting);
        Assert.Equal("a", _service.CurrentTrack?.Path);
    }

    [Fact]
    public async Task SetReplayGain_WhileTheDeviceOpens_StillCounts()
    {
        _engine.IsSlowToStart = true;
        var starting = _service.PlayAsync([TestTracks.Create("a", trackGainDb: -6)], 0);
        await _engine.WaitForOpeningAsync();

        _service.SetReplayGain(ReplayGainMode.Off);
        _engine.FinishOpening();
        await starting;

        Assert.Equal((0, 0), _engine.Gains);
    }

    [Fact]
    public async Task DeviceLost_IsNotCountedAsPlayed()
    {
        var finished = 0;
        _service.TrackFinished += (_, _) => finished++;
        await _service.PlayAsync(TestTracks.Many("a"), 0);
        _engine.Position = TimeSpan.FromMinutes(2);

        await _service.HandleOutputInterruptedAsync(new(OutputInterruption.DeviceLost, "Headphones"));
        await _service.TogglePauseAsync();

        Assert.Equal(0, finished);
    }
}
