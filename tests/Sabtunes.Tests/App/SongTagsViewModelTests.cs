using Sabtunes.App.ViewModels.Tags;
using Sabtunes.Core.Application.Tagging;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.App;

public sealed class SongTagsViewModelTests : IDisposable
{
    private readonly InMemorySongTagEdits _edits = new();
    private readonly SongTagService _service;
    private readonly SongTagsViewModel _tags;

    public SongTagsViewModelTests()
    {
        _service = new SongTagService(new FakeTagModel(), new InMemorySongSounds(), _edits);
        _tags = new SongTagsViewModel(_service);
    }

    public void Dispose() => _service.Dispose();

    [Fact]
    public async Task Add_AndRemove_AreKeptForAllSongs()
    {
        await _tags.LoadCommand.ExecuteAsync([TestTracks.Create("a"), TestTracks.Create("b")]);
        Assert.False(_tags.CanAdd);

        _tags.NewTag = " Study ";
        await _tags.AddCommand.ExecuteAsync(null);
        _tags.NewTag = "Sleep";
        await _tags.AddCommand.ExecuteAsync(null);
        await _tags.RemoveCommand.ExecuteAsync("Study");

        Assert.Equal(["Sleep"], _tags.Tags);
        Assert.Equal(["Sleep"], _service.GetTags().Of("a"));
        Assert.Equal(["Sleep"], _service.GetTags().Of("b"));
    }

    [Fact]
    public async Task Load_SeveralSongs_ShowsWhatTheyShare()
    {
        await _service.EditAsync([new("a", "Study", true), new("a", "Sleep", true), new("b", "sleep", true)]);

        await _tags.LoadCommand.ExecuteAsync([TestTracks.Create("a"), TestTracks.Create("b")]);

        Assert.Equal(["Sleep"], _tags.Tags);
    }

    [Fact]
    public async Task Add_CannotBeStored_IsNotShownEither()
    {
        await _tags.LoadCommand.ExecuteAsync([TestTracks.Create("a")]);
        _edits.IsLocked = true;
        _tags.NewTag = "Study";

        await Assert.ThrowsAsync<IOException>(() => _tags.AddCommand.ExecuteAsync(null));

        Assert.Empty(_tags.Tags);
    }

    [Fact]
    public async Task Add_WhileTheTagsAreLoading_Waits()
    {
        using var reading = new ManualResetEventSlim();
        _edits.Read = reading.Wait;
        var loading = _tags.LoadCommand.ExecuteAsync([TestTracks.Create("a")]);
        _tags.NewTag = "Study";

        Assert.False(_tags.CanAdd);
        reading.Set();
        await loading;

        Assert.True(_tags.CanAdd);
    }
}
