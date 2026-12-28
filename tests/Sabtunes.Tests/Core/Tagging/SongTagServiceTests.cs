using Sabtunes.Core.Application.Tagging;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Tagging;

public sealed class SongTagServiceTests : IDisposable
{
    private const string Song = "a";

    private readonly InMemorySongTagEdits _edits = new();
    private readonly SongTagService _service;

    public SongTagServiceTests() => _service = new SongTagService(new FakeTagModel(), new InMemorySongSounds(), _edits);

    public void Dispose() => _service.Dispose();

    [Fact]
    public void GetTags_ChangedWhileReading_ReadsThemAgainNextTime()
    {
        _edits.Read = () =>
        {
            _edits.Read = () => { };
            _edits.Save([new SongTagEdit(Song, "Study", true)]);
            _service.Refresh();
        };
        _service.GetTags();

        Assert.Equal(["Study"], _service.GetTags().Of(Song));
    }

    [Fact]
    public async Task Edit_SeveralAtOnce_TheLastOneCounts()
    {
        await Task.WhenAll(Enumerable.Range(0, 51).Select(number => _service.EditAsync([new SongTagEdit(Song, "Study", number % 2 == 0)])));

        Assert.Equal(["Study"], _service.GetTags().Of(Song));
    }
}
