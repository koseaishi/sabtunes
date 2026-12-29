using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Settings;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

public sealed class SoundOutputServiceTests : IDisposable
{
    private static readonly OutputChoice Headphones = new() { DeviceId = "headphones", DeviceName = "Headphones" };
    private static readonly OutputChoice Exclusive = Headphones with { Kind = OutputKind.Exclusive };

    private readonly FakeAudioEngine _engine = new();
    private readonly PlaybackService _playback;
    private readonly UserSettingsService _settings = new(new InMemoryUserSettingsStore());
    private readonly SoundOutputService _sound;

    public SoundOutputServiceTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _sound = new SoundOutputService(_playback, _settings);
    }

    public void Dispose()
    {
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task UseOutput_WhilePlaying_GoesOnThereAtTheSamePosition_AndIsStored()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b"), 0);
        _engine.Position = TimeSpan.FromSeconds(42);

        await _sound.UseOutputAsync(Headphones);

        Assert.Equal(Headphones, _engine.Output);
        Assert.Equal(["a", "a"], _engine.Played.Select(track => track.Path));
        Assert.Equal(TimeSpan.FromSeconds(42), _engine.LastStartAt);
        Assert.Equal("b", _engine.QueuedNext?.Path);
        Assert.Equal(Headphones, _settings.Current.Sound.Output);
    }

    [Fact]
    public async Task UseOutput_WhilePaused_StaysPausedAtTheSamePosition()
    {
        await _playback.PlayAsync(TestTracks.Many("a"), 0);
        await _playback.TogglePauseAsync();
        _engine.Position = TimeSpan.FromSeconds(42);

        await _sound.UseOutputAsync(Headphones);

        Assert.Single(_engine.Played);
        Assert.Equal(TimeSpan.FromSeconds(42), _playback.Position);
        await _playback.TogglePauseAsync();
        Assert.Equal(TimeSpan.FromSeconds(42), _engine.LastStartAt);
    }

    [Fact]
    public async Task UseOutput_AfterTheLastSong_DoesNotPlayItAgain()
    {
        await _playback.PlayAsync(TestTracks.Many("a"), 0);
        _engine.SimulateEnd();
        await _playback.HandlePlaybackEndedAsync();

        await _sound.UseOutputAsync(Headphones);

        Assert.Single(_engine.Played);
        Assert.Equal(PlayerState.Stopped, _playback.State);
    }

    [Fact]
    public async Task UseOutput_PastTheWindowsMixer_WarnsOfTheLoudnessFirst()
    {
        var usesAtWarning = -1;
        _sound.LoudnessRisked += (_, _) => usesAtWarning = _engine.OutputUses;

        await _sound.UseOutputAsync(Headphones);
        Assert.Equal(-1, usesAtWarning);

        await _sound.UseOutputAsync(Exclusive);
        Assert.Equal(1, usesAtWarning);
        usesAtWarning = -1;

        await _sound.UseOutputAsync(Exclusive with { DeviceId = "other" });
        Assert.Equal(-1, usesAtWarning);
    }

    [Fact]
    public async Task ToggleUntouched_PausesFirst_ThenPlaysFullWithoutReplayGain()
    {
        await _sound.UseOutputAsync(Exclusive);
        _playback.Volume.Level = 0.2;
        await _playback.PlayAsync([TestTracks.Create("a", trackGainDb: -6)], 0);

        await _sound.ToggleUntouchedAsync();

        Assert.Equal(PlayerState.Paused, _playback.State);
        Assert.Equal(1, _engine.Volume);
        Assert.Equal((0, 0), _engine.Gains);
        _playback.Volume.Level = 0;
        Assert.Equal(0, _engine.Volume);
        _playback.Volume.Level = 0.2;

        await _sound.ToggleUntouchedAsync();

        Assert.Equal(0.2, _engine.Volume);
        Assert.Equal((-6, 0), _engine.Gains);
    }

    [Fact]
    public async Task Untouched_DoesNotCountWithTheWindowsMixer_AndPausesWhenItComesBack()
    {
        await _sound.UseOutputAsync(Exclusive);
        await _sound.ToggleUntouchedAsync();
        _playback.Volume.Level = 0.2;
        await _sound.UseOutputAsync(Headphones);
        Assert.Equal(0.2, _engine.Volume);
        await _playback.PlayAsync(TestTracks.Many("a"), 0);

        await _sound.UseOutputAsync(Exclusive);

        Assert.Equal(1, _engine.Volume);
        Assert.Equal(PlayerState.Stopped, _playback.State);
        Assert.Single(_engine.Played);
    }

    [Fact]
    public async Task Untouched_WhileATrackIsStarting_WaitsForPlay()
    {
        await _sound.RestoreAsync(new SoundSettings { Output = Headphones, WantsUntouched = true });
        _engine.IsSlowToStart = true;
        var starting = _playback.PlayAsync(TestTracks.Many("a"), 0);
        await _engine.WaitForOpeningAsync();

        await _sound.UseOutputAsync(Exclusive);
        await starting;

        Assert.Empty(_engine.Played);
        Assert.False(_playback.IsStarting);
    }

    [Fact]
    public async Task Untouched_OnAnotherDevice_WaitsForPlay()
    {
        await _sound.RestoreAsync(new SoundSettings { Output = Exclusive, WantsUntouched = true });
        await _playback.PlayAsync(TestTracks.Many("a"), 0);

        await _sound.UseOutputAsync(Exclusive with { DeviceId = "other" });

        Assert.Single(_engine.Played);
        Assert.Equal(PlayerState.Stopped, _playback.State);
    }

    [Fact]
    public async Task Changes_WhileTheDeviceOpens_StoreTheNewestChoice()
    {
        await _playback.PlayAsync(TestTracks.Many("a"), 0);
        _engine.IsSlowToStart = true;
        var first = _sound.UseOutputAsync(Exclusive);
        await _engine.WaitForOpeningAsync();

        await _sound.SetReplayGainAsync(ReplayGainMode.Off);
        _engine.FinishOpening();
        await first;

        Assert.Equal(new SoundSettings { Output = Exclusive, ReplayGain = ReplayGainMode.Off }, _settings.Current.Sound);
    }

    [Fact]
    public async Task SetReplayGain_AppliesToWhatPlaysAndToWhatComes()
    {
        await _playback.PlayAsync([TestTracks.Create("a", trackGainDb: -6, albumGainDb: -3), TestTracks.Create("b", trackGainDb: -8)], 0);

        await _sound.SetReplayGainAsync(ReplayGainMode.Track);
        Assert.Equal((-6, -8), _engine.Gains);

        await _sound.SetReplayGainAsync(ReplayGainMode.Off);
        Assert.Equal((0, 0), _engine.Gains);
        await _playback.NextAsync();
        Assert.Equal(0, _engine.Played[^1].GainDb);
    }

    [Fact]
    public async Task Restore_UsesTheOutputWithoutPlaying()
    {
        await _sound.RestoreAsync(new SoundSettings { Output = Exclusive, WantsUntouched = true });

        Assert.Equal(Exclusive, _engine.Output);
        Assert.Equal(1, _engine.Volume);
        Assert.Empty(_engine.Played);
    }
}
