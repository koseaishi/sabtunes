using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Tags;
using Sabtunes.Infrastructure.Audio;
using Sabtunes.Infrastructure.Tags;

namespace Sabtunes.Tests.Infrastructure;

/// <summary>
/// Edits tags in real files. What matters most: a failure leaves the file exactly as it was.
/// </summary>
[Collection(BassTests.Name)]
public sealed class TagLibTagStoreTests : IDisposable
{
    private const int NoSoundDevice = 0;

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 4, 5];

    private static readonly Dictionary<TagField, string> AllValues = new()
    {
        [TagField.Title] = "夏の終わり",
        [TagField.Artist] = "First; Second",
        [TagField.AlbumArtist] = "First",
        [TagField.Album] = "Album",
        [TagField.Genre] = "Rock; Ambient",
        [TagField.Year] = "2024",
        [TagField.TrackNumber] = "3",
        [TagField.DiscNumber] = "2",
    };

    private readonly TemporaryDirectory _directory = new();
    private readonly TagLibTagStore _store = new(NullLogger<TagLibTagStore>.Instance);

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData("song.mp3")]
    [InlineData("song.wav")]
    [InlineData("song.m4a")]
    public void Write_EveryField_ReadsBackAndClearsAgain(string name)
    {
        var path = WriteSong(name);

        _store.Write(path, new TagEdit(AllValues, new CoverEdit(Jpeg)));

        var tags = _store.Read(path);
        Assert.Equal(AllValues, tags.Values);
        Assert.Equal(Jpeg, tags.Cover);

        // Replacing leaves no second cover behind.
        _store.Write(path, new TagEdit(new Dictionary<TagField, string>(), new CoverEdit(Png)));
        using (var written = TagLib.File.Create(path))
        {
            Assert.Equal(Png, Assert.Single(written.Tag.Pictures).Data.Data);
        }

        _store.Write(path, new TagEdit(AllValues.ToDictionary(value => value.Key, _ => ""), new CoverEdit(null)));

        tags = _store.Read(path);
        Assert.All(tags.Values, value => Assert.Equal("", value.Value));
        Assert.Null(tags.Cover);
        Assert.Equal([path], Directory.GetFiles(_directory.Path));
    }

    [Fact]
    public void Write_OneField_LeavesTheOthersAndTheSoundAlone()
    {
        var path = WriteSong("song.mp3");
        var sound = File.ReadAllBytes(path);
        _store.Write(path, new TagEdit(AllValues, new CoverEdit(Jpeg)));

        _store.Write(path, Edit(TagField.Title, "Other"));

        var tags = _store.Read(path);
        Assert.Equal(new Dictionary<TagField, string>(AllValues) { [TagField.Title] = "Other" }, tags.Values);
        Assert.Equal(Jpeg, tags.Cover);
        Assert.True(File.ReadAllBytes(path).AsSpan().IndexOf(sound) >= 0);
    }

    [Fact]
    public void Write_NewCover_KeepsTheOtherPictures()
    {
        var path = WriteSong("song.mp3");
        using (var file = TagLib.File.Create(path))
        {
            file.Tag.Pictures =
            [
                new TagLib.Picture(new TagLib.ByteVector(Png)) { Type = TagLib.PictureType.BackCover },
                new TagLib.Picture(new TagLib.ByteVector(Jpeg)) { Type = TagLib.PictureType.FrontCover },
            ];
            file.Save();
        }

        byte[] newCover = [.. Jpeg, 9];
        _store.Write(path, new TagEdit(new Dictionary<TagField, string>(), new CoverEdit(newCover)));

        Assert.Equal(newCover, _store.Read(path).Cover);
        using var written = TagLib.File.Create(path);
        Assert.Equal(2, written.Tag.Pictures.Length);
        Assert.Contains(written.Tag.Pictures, picture => picture.Type == TagLib.PictureType.BackCover);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Write_Cover_NeverTouchesOtherAttachments(bool isAdding)
    {
        byte[] cuePoints = [1, 2, 3, 4];
        var path = WriteSong("song.mp3");
        using (var file = TagLib.File.Create(path))
        {
            file.Tag.Pictures =
            [
                new TagLib.Picture(new TagLib.ByteVector(cuePoints)) { Type = TagLib.PictureType.NotAPicture, MimeType = "application/octet-stream", Description = "Serato" },
            ];
            file.Save();
        }

        Assert.Null(_store.Read(path).Cover);
        _store.Write(path, new TagEdit(new Dictionary<TagField, string>(), new CoverEdit(isAdding ? Jpeg : null)));

        Assert.Equal(isAdding ? Jpeg : null, _store.Read(path).Cover);
        using var written = TagLib.File.Create(path);
        var attachment = Assert.Single(written.Tag.Pictures, picture => picture.Type == TagLib.PictureType.NotAPicture);
        Assert.Equal(cuePoints, attachment.Data.Data);
        Assert.Equal("Serato", attachment.Description);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void Write_ArtistWithASlash_StaysOneArtist(byte tagVersion)
    {
        var path = WriteSong("song.mp3");
        using (var file = TagLib.File.Create(path))
        {
            ((TagLib.Id3v2.Tag)file.GetTag(TagLib.TagTypes.Id3v2, create: true)).Version = tagVersion;
            file.Tag.Performers = ["AC/DC"];
            file.Save();
        }

        Assert.Equal("AC/DC", _store.Read(path).Values[TagField.Artist]);
        Assert.Equal("AC/DC", new TagLibTagReader().Read(path).Artist);

        _store.Write(path, Edit(TagField.AlbumArtist, "AC/DC; Guest"));

        Assert.Equal("AC/DC; Guest", _store.Read(path).Values[TagField.AlbumArtist]);
        Assert.Equal("AC/DC", _store.Read(path).Values[TagField.Artist]);
    }

    [Fact]
    public void Write_PictureOfAnotherKind_IsRefusedAndTheFileUnchanged() =>
        AssertRefused(WriteSong("song.mp3"), new TagEdit(AllValues, new CoverEdit([1, 2, 3])));

    [Fact]
    public void Write_ReadOnlyFile_IsRefusedAndTheFileUnchanged()
    {
        var path = WriteSong("song.mp3");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            AssertRefused(path, Edit(TagField.Title, "Other"));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Write_FileLockedByAnotherProgram_IsRefusedAndTheFileUnchanged()
    {
        var path = WriteSong("song.mp3");

        // Reading is shared but replacing is not, as with programs that hold on to a file.
        using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        AssertRefused(path, Edit(TagField.Title, "Other"));
    }

    [Fact]
    public void Write_MissingFile_IsRefused() =>
        Assert.Throws<TagWriteException>(() => _store.Write(Path.Join(_directory.Path, "gone.mp3"), Edit(TagField.Title, "Other")));

    [Fact]
    public async Task Write_WhileTheSongPlays_PlaybackCarriesOn()
    {
        using var engine = new BassAudioEngine(NullLogger<BassAudioEngine>.Instance, NoSoundDevice);
        var path = WriteSong("song.wav");
        Assert.True(engine.TryOpen(path, 0, out var track, out _));
        Assert.True(engine.Play(track, TimeSpan.Zero));

        _store.Write(path, Edit(TagField.Title, "Other"));

        Assert.Equal("Other", _store.Read(path).Values[TagField.Title]);
        var position = engine.Position;
        for (var attempt = 0; attempt < 100 && engine.Position <= position; attempt++)
        {
            await Task.Delay(20);
        }

        Assert.True(engine.Position > position);
    }

    private static TagEdit Edit(TagField field, string value) => new(new Dictionary<TagField, string> { [field] = value }, Cover: null);

    private string WriteSong(string name) => Path.GetExtension(name) switch
    {
        ".wav" => SilentAudio.WriteWav(_directory.Path, name, seconds: 10),
        ".m4a" => SilentAudio.WriteM4a(_directory.Path, name),
        _ => SilentAudio.WriteMp3(_directory.Path, name, seconds: 2),
    };

    private void AssertRefused(string path, TagEdit edit)
    {
        var before = File.ReadAllBytes(path);

        Assert.Throws<TagWriteException>(() => _store.Write(path, edit));

        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(_directory.Path));
    }
}
