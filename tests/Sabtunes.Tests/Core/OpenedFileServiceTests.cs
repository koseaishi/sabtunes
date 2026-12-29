using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Sabtunes.Core.Application.Playback;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core;

/// <summary>
/// Files opened from Explorer.
/// </summary>
public sealed class OpenedFileServiceTests : IDisposable
{
    private const string Folder = @"C:\M";

    private readonly FakeAudioEngine _engine = new();
    private readonly FakeAudioFileSource _files = new();
    private readonly FakeTagReader _tags = new();
    private readonly ManualTimeProvider _time = new();
    private readonly PlaybackService _playback;
    private readonly OpenedFileService _opened;

    public OpenedFileServiceTests()
    {
        _playback = new PlaybackService(_engine, Options.Create(new PlaybackOptions()), NullLogger<PlaybackService>.Instance);
        _opened = new OpenedFileService(
            new InMemoryLibraryRepository(), _files, _tags, _playback, _time, NullLogger<OpenedFileService>.Instance);
    }

    public void Dispose()
    {
        _playback.Dispose();
        _engine.Dispose();
    }

    [Fact]
    public async Task Open_NothingQueued_PlaysTheFile()
    {
        await _opened.OpenAsync([AddFile("new.mp3")]);

        Assert.Equal("new", _playback.CurrentTrack?.Title);
        Assert.Single(_playback.Queue);
    }

    [Fact]
    public async Task Open_WhileSomethingPlays_StartsAtOnceAndKeepsTheQueue()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _opened.OpenAsync([AddFile("new.mp3")]);

        Assert.Equal(["a", @"C:\M\new.mp3", "b"], Queued());
        Assert.Equal("new", _playback.CurrentTrack?.Title);
    }

    [Fact]
    public async Task Open_FilesOfOneSelection_FollowTheFirst_ButALaterOneStarts()
    {
        await _playback.PlayAsync(TestTracks.Many("a", "b"), 0);

        await _opened.OpenAsync([AddFile("1.mp3")]);
        await _opened.OpenAsync([AddFile("2.mp3")]);
        Assert.Equal("1", _playback.CurrentTrack?.Title);
        Assert.Equal(["a", @"C:\M\1.mp3", @"C:\M\2.mp3", "b"], Queued());

        _time.Advance(TimeSpan.FromSeconds(10));
        await _opened.OpenAsync([AddFile("3.mp3")]);
        Assert.Equal("3", _playback.CurrentTrack?.Title);
    }

    [Fact]
    public async Task Open_NotAnAudioFileOrBroken_ChangesNothing()
    {
        await _playback.PlayAsync(TestTracks.Many("a"), 0);
        var broken = AddFile("broken.mp3");
        _tags.BrokenPaths.Add(broken);

        await _opened.OpenAsync([@"C:\M\notes.txt", broken]);

        Assert.Equal(["a"], Queued());
        Assert.Equal("a", _playback.CurrentTrack?.Path);
    }

    private string AddFile(string name) => _files.AddFile(Folder, name).Path;

    private IEnumerable<string> Queued() => _playback.Queue.Select(item => item.Track.Path);
}
