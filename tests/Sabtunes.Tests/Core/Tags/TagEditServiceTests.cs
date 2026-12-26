using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Tags;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Tags;

public sealed class TagEditServiceTests : IDisposable
{
    private static readonly byte[] Cover = [1, 2, 3];

    private readonly InMemoryTagStore _store = new();
    private readonly TagEditService _service;

    public TagEditServiceTests()
    {
        _service = new TagEditService(_store, NullLogger<TagEditService>.Instance);
    }

    public void Dispose() => _store.Dispose();

    [Fact]
    public void Read_SeveralFiles_KeepsOnlyWhatTheyShare()
    {
        _store.Add("a", Cover, (TagField.Title, "One"), (TagField.Album, "Album"));
        _store.Add("b", [1, 2, 3], (TagField.Title, "Two"), (TagField.Album, "Album"));

        var sheet = _service.Read(["a", "b"], CancellationToken.None);

        Assert.Null(sheet.Values[TagField.Title]);
        Assert.Equal("Album", sheet.Values[TagField.Album]);
        Assert.Equal("", sheet.Values[TagField.Genre]);
        Assert.Equal(Cover, sheet.Cover);
        Assert.False(sheet.HasDifferentCovers);
    }

    [Fact]
    public void Read_DifferingValue_StaysMixedWhenALaterFileMatchesTheFirst()
    {
        _store.Add("a", null, (TagField.Title, "One"));
        _store.Add("b", null, (TagField.Title, "Two"));
        _store.Add("c", null, (TagField.Title, "One"));

        Assert.Null(_service.Read(["a", "b", "c"], CancellationToken.None).Values[TagField.Title]);
    }

    [Fact]
    public void Read_CoverMissingInTheFirstFile_CountsAsDifferent()
    {
        _store.Add("a");
        _store.Add("b", Cover);

        var sheet = _service.Read(["a", "b"], CancellationToken.None);

        Assert.Equal(Cover, sheet.Cover);
        Assert.True(sheet.HasDifferentCovers);
    }

    [Fact]
    public void Save_ChangesOnlyTheNamedFields_AndSkipsFilesThatAlreadyMatch()
    {
        _store.Add("a", Cover, (TagField.Title, "One"), (TagField.Album, "Old"));
        _store.Add("b", Cover, (TagField.Title, "Two"), (TagField.Album, "New"));

        var failures = _service.Save(["a", "b"], Edit((TagField.Album, "New")), progress: null);

        Assert.Empty(failures);
        var write = Assert.Single(_store.Writes);
        Assert.Equal("a", write.Path);
        Assert.Equal("One", _store.Files["a"].Values[TagField.Title]);
        Assert.Equal("New", _store.Files["a"].Values[TagField.Album]);
        Assert.Equal(Cover, _store.Files["a"].Cover);
    }

    [Fact]
    public void Save_BadFiles_AreReportedAndTheOthersStillSaved()
    {
        _store.Add("locked");
        _store.Add("crashing");
        _store.Add("fine");
        _store.LockedPaths.Add("locked");
        _store.CrashingPaths.Add("crashing");

        var failures = _service.Save(["locked", "crashing", "fine"], Edit((TagField.Genre, "Rock")), progress: null);

        Assert.Equal(["locked", "crashing"], failures.Select(failure => failure.Path));
        Assert.Equal("locked", failures[0].Reason);
        Assert.Equal("Rock", _store.Files["fine"].Values[TagField.Genre]);
    }

    [Fact]
    public void Save_RemovingACover_SkipsFilesWithoutOne()
    {
        _store.Add("a", Cover);
        _store.Add("b");

        _service.Save(["a", "b"], new TagEdit(new Dictionary<TagField, string>(), new CoverEdit(null)), progress: null);

        Assert.Equal("a", Assert.Single(_store.Writes).Path);
        Assert.Null(_store.Files["a"].Cover);
    }

    private static TagEdit Edit(params (TagField Field, string Value)[] values) =>
        new(values.ToDictionary(value => value.Field, value => value.Value), Cover: null);
}
