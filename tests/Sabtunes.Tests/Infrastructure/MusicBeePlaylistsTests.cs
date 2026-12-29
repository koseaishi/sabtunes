using Microsoft.Extensions.Logging.Abstractions;
using Sabtunes.Core.Application.Playlists;
using Sabtunes.Infrastructure.Playlists;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Infrastructure;

public sealed class MusicBeePlaylistsTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    private string Settings => Path.Join(_directory.Path, "settings");

    private string UsualLibrary => Path.Join(_directory.Path, "usual");

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void NoMusicBee_FindsNothing()
    {
        var found = Find();

        Assert.Empty(found.Playlists);
        Assert.Equal(0, found.UnreadableCount);
    }

    [Fact]
    public void Playlists_OfAllLibraries_AreFoundOnce_AndEmptyOnesLeftOut()
    {
        var other = Path.Join(_directory.Path, "other");
        AddPlaylist(UsualLibrary, "b.mbp", MusicBeeFile.Create(@"C:\M\1.ogg"));
        AddPlaylist(UsualLibrary, "empty.mbp", MusicBeeFile.Create());
        AddPlaylist(Path.Join(other), "a.mbp", MusicBeeFile.Create(@"C:\M\2.ogg", @"C:\M\3.ogg"));
        AddPlaylist(other, Path.Join("folder", "ん.mbp"), MusicBeeFile.Create(@"C:\M\4.ogg"));
        AddPlaylist(other, "damaged.mbp", [1, 2, 3]);
        AddPlaylist(other, "auto.xautopf", [1, 2, 3]);
        WriteSettings($"""
            <ApplicationSettings>
              <ENV_LibPath>{other}\</ENV_LibPath>
              <ENV_KnownLib><string>{other}\</string><string>{UsualLibrary}\</string><string>Z:\gone\</string></ENV_KnownLib>
            </ApplicationSettings>
            """);

        var found = Find();

        Assert.Equal(["a", "b", "ん"], found.Playlists.Select(playlist => playlist.Name));
        Assert.Equal([@"C:\M\2.ogg", @"C:\M\3.ogg"], found.Playlists[0].Paths);
        Assert.Equal(1, found.UnreadableCount);
    }

    // As MusicBee writes them.
    [Theory]
    [InlineData("\u0001")]
    [InlineData("&#x1;")]
    public void Settings_WithControlCharacters_AreRead(string character)
    {
        var library = Path.Join(_directory.Path, "音楽");
        AddPlaylist(library, "a.mbp", MusicBeeFile.Create(@"C:\M\1.ogg"));
        WriteSettings($"<ApplicationSettings><Columns>1{character}2</Columns><ENV_LibPath>{library}</ENV_LibPath></ApplicationSettings>");

        Assert.Single(Find().Playlists);
    }

    [Fact]
    public void DamagedSettings_StillFindTheUsualLibrary()
    {
        AddPlaylist(UsualLibrary, "a.mbp", MusicBeeFile.Create(@"C:\M\1.ogg"));
        WriteSettings("<ApplicationSettings><ENV_LibPath>");

        Assert.Single(Find().Playlists);
    }

    private ForeignPlaylists Find() =>
        new MusicBeePlaylists(new MusicBeeFolders(Settings, UsualLibrary), NullLogger<MusicBeePlaylists>.Instance).Find();

    private void WriteSettings(string content)
    {
        Directory.CreateDirectory(Settings);
        File.WriteAllText(Path.Join(Settings, "MusicBee3Settings.ini"), content);
    }

    private static void AddPlaylist(string library, string name, byte[] content)
    {
        var path = Path.Join(library, "Playlists", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "");
        File.WriteAllBytes(path, content);
    }
}
