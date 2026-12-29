using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Core.Application.Scrobbling;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Scrobbling;

public sealed class ScrobbleServiceTests : IDisposable
{
    private static readonly LastFmException Offline = new(LastFmProblem.Temporary, "offline");

    private static readonly LastFmAccount LiveAccount = FakeLastFm.Account with { IsLive = true };

    private readonly FakeAudioEngine _engine = new();
    private readonly PlaybackService _playback;
    private readonly InMemoryPendingScrobbles _pending = new();
    private readonly FakeLastFm _lastFm = new() { Saved = LiveAccount };
    private readonly ManualTimeProvider _time = new();
    private readonly ScrobbleService _service;

    public ScrobbleServiceTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _service = new ScrobbleService(_playback, _pending, _lastFm, _lastFm, _time, NullLogger<ScrobbleService>.Instance);
    }

    public void Dispose()
    {
        _service.Dispose();
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task Play_PastHalf_IsSentWithTheTimeItStarted()
    {
        _service.Start();
        var started = _time.GetUtcNow().UtcDateTime;

        await PlayThroughAsync("a.flac");
        await _service.FlushAsync();

        var sent = Assert.Single(Assert.Single(_lastFm.Batches));
        Assert.Equal(("a", started), (sent.Title, sent.StartedUtc));
        Assert.Equal(["a", "next"], _lastFm.NowPlaying);
        Assert.Equal(0, _pending.Count());
    }

    [Fact]
    public async Task Play_NotLive_IsCollectedForAnHour()
    {
        _lastFm.Saved = FakeLastFm.Account;
        _service.Start();
        await _service.FlushAsync();

        await PlayThroughAsync("a.flac");
        await PlayThroughAsync("b.flac");
        await _service.FlushAsync();
        Assert.Empty(_lastFm.Batches);
        Assert.Equal(3, _service.Status.WaitingCount);

        // The timer looks too, but this clock does not run timers; the end of "next" does the same.
        _time.Advance(TimeSpan.FromHours(1));
        await _playback.PlayAsync([TestTracks.Create("last.flac")], 0);
        await _service.FlushAsync();

        Assert.Equal(["a", "next", "b", "next"], Assert.Single(_lastFm.Batches).Select(scrobble => scrobble.Title));
        Assert.Empty(_lastFm.NowPlaying);
    }

    [Fact]
    public async Task Play_NotLiveAfterAFailure_IsSentWithoutWaitingAnHour()
    {
        _lastFm.Saved = FakeLastFm.Account;
        _lastFm.Failure = Offline;
        _pending.Add(CreateScrobble());
        _service.Start();
        await _service.FlushAsync();
        Assert.Same(Offline, _service.Status.Problem);

        _lastFm.Failure = null;
        await PlayThroughAsync("a.flac");
        await _service.FlushAsync();

        Assert.Contains("Song", _lastFm.Batches[0].Select(scrobble => scrobble.Title));
        Assert.Null(_service.Status.Problem);
    }

    [Fact]
    public async Task Play_NotLiveButARequestIsFull_IsSentAtOnce()
    {
        _lastFm.Saved = FakeLastFm.Account;
        _service.Start();
        await _service.FlushAsync();
        for (var i = 0; i < ILastFmClient.BatchSize - 1; i++)
        {
            _pending.Add(CreateScrobble());
        }

        await PlayThroughAsync("a.flac");
        await _service.FlushAsync();

        Assert.Equal(ILastFmClient.BatchSize, _lastFm.Batches[0].Count);
    }

    [Fact]
    public async Task SetLiveAsync_On_SendsWhatWasCollectedAndIsKeptWhenConnectingAgain()
    {
        _lastFm.Saved = FakeLastFm.Account;
        _service.Start();
        await _service.FlushAsync();
        await PlayThroughAsync("a.flac");

        await _service.SetLiveAsync(true);
        await _service.ConnectAsync(FakeLastFm.Account with { SessionKey = "new" });
        await _service.FlushAsync();

        Assert.Equal("a", Assert.Single(Assert.Single(_lastFm.Batches)).Title);
        Assert.True(_lastFm.Saved?.IsLive);
    }

    [Fact]
    public async Task Play_SkippedEarly_IsNotSent()
    {
        _service.Start();
        await _playback.PlayAsync([TestTracks.Create("a.flac")], 0);
        _engine.Position = TimeSpan.FromSeconds(20);
        await _playback.PlayAsync([TestTracks.Create("next.flac")], 0);
        await _service.FlushAsync();

        Assert.Empty(_lastFm.Batches);
    }

    [Fact]
    public async Task Play_Offline_WaitsAndGoesOutWithTheNext()
    {
        _service.Start();
        _lastFm.Failure = Offline;
        await PlayThroughAsync("a.flac");
        await _service.FlushAsync();
        Assert.Equal(1, _service.Status.WaitingCount);
        Assert.Same(Offline, _service.Status.Problem);

        _lastFm.Failure = null;
        await PlayThroughAsync("b.flac");
        await _service.FlushAsync();

        Assert.Equal(["a", "next", "b"], _lastFm.Batches.SelectMany(batch => batch).Select(scrobble => scrobble.Title));
        Assert.Equal(new ScrobbleStatus(LiveAccount, WaitingCount: 0, Problem: null), _service.Status);
    }

    [Fact]
    public async Task Start_PlaysLeftFromLastTime_AreSentInBatches()
    {
        for (var i = 0; i < ILastFmClient.BatchSize + 1; i++)
        {
            _pending.Add(CreateScrobble());
        }

        _service.Start();
        await _service.FlushAsync();

        Assert.Equal([ILastFmClient.BatchSize, 1], _lastFm.Batches.Select(batch => batch.Count));
    }

    [Fact]
    public async Task Send_OnePlayNotAccepted_DropsOnlyThatOne()
    {
        _lastFm.RefusedTitle = "Bad";
        _pending.Add(CreateScrobble());
        _pending.Add(CreateScrobble() with { Title = "Bad" });
        _pending.Add(CreateScrobble() with { Title = "Last" });

        _service.Start();
        await _service.FlushAsync();

        Assert.Equal(["Song", "Last"], _lastFm.Batches.SelectMany(batch => batch).Select(scrobble => scrobble.Title));
        Assert.Equal(0, _pending.Count());
    }

    [Fact]
    public async Task Play_WhileARequestHangs_IsStoredAtOnceAndTheProfileShown()
    {
        _lastFm.IsHanging = true;
        _pending.Add(CreateScrobble());
        _service.Start();
        await WaitUntilAsync(() => _service.Status.Account is not null);

        await PlayThroughAsync("a.flac");

        await WaitUntilAsync(() => _pending.Count() == 2);
    }

    [Fact]
    public void ToString_Account_KeepsItsSecrets() =>
        Assert.DoesNotContain("se", new ScrobbleStatus(FakeLastFm.Account, 0, null).ToString().Replace("Scrobble", ""), StringComparison.Ordinal);

    [Fact]
    public async Task Play_WhilePausedOrNotConnected_IsNotKept()
    {
        _service.Start();
        await _service.SetEnabledAsync(false);
        await PlayThroughAsync("a.flac");
        await _service.DisconnectAsync();
        await PlayThroughAsync("b.flac");
        await _service.FlushAsync();

        Assert.Empty(_lastFm.Batches);
        Assert.Empty(_lastFm.NowPlaying);
        Assert.Equal(0, _pending.Count());
        Assert.Null(_lastFm.Saved);
    }

    [Theory]
    [InlineData("listener", 1)]
    [InlineData("someone else", 0)]
    public async Task ConnectAsync_WaitingPlays_GoOnlyToTheProfileTheyWereFor(string userName, int expectedSent)
    {
        _lastFm.Failure = Offline;
        _pending.Add(CreateScrobble());
        _service.Start();
        await _service.FlushAsync();
        _lastFm.Failure = null;

        await _service.ConnectAsync(FakeLastFm.Account with { UserName = userName, SessionKey = "new" });
        await _service.FlushAsync();

        Assert.Equal(expectedSent, _lastFm.Batches.Sum(batch => batch.Count));
        Assert.Equal(userName, _lastFm.Saved?.UserName);
    }

    [Fact]
    public async Task Dispose_WhileSending_KeepsThePlayAndTheOnesAfterIt()
    {
        _service.Start();
        await _service.FlushAsync();
        _lastFm.IsHanging = true;
        await PlayThroughAsync("a.flac");
        await PlayThroughAsync("b.flac");

        _service.Dispose();

        await WaitUntilAsync(() => _pending.Count() == 3);
        Assert.Equal(["a", "next", "b"], _pending.GetOldest(10).Select(entry => entry.Scrobble.Title));
    }

    [Theory]
    [InlineData("A; B", "Song", 180, "A")]
    [InlineData("", "Song", 180, null)]
    [InlineData("A", "", 180, null)]
    [InlineData("A", "Song", 30, null)]
    public void TryCreate_Track_FollowsTheRulesOfLastFm(string artist, string title, int seconds, string? expectedArtist)
    {
        var track = TestTracks.Create("a.flac") with { Artist = artist, Title = title, Duration = TimeSpan.FromSeconds(seconds) };

        Assert.Equal(expectedArtist, Scrobble.TryCreate(track, DateTime.UnixEpoch)?.Artist);
    }

    private static Scrobble CreateScrobble() => new("Artist", "Song", "", "", 0, TimeSpan.FromMinutes(3), DateTime.UnixEpoch);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; !condition(); attempt++)
        {
            Assert.True(attempt < 200, "It did not happen in time.");
            await Task.Delay(10);
        }
    }

    // Plays a song past its half, then moves on to one called "next".
    private async Task PlayThroughAsync(string path)
    {
        await _playback.PlayAsync([TestTracks.Create(path)], 0);
        _time.Advance(TimeSpan.FromMinutes(2));
        _engine.Position = TimeSpan.FromMinutes(2);
        await _playback.PlayAsync([TestTracks.Create("next.flac")], 0);
    }
}
