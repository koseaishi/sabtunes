using Sabtunes.Core.Application.Playlists;
using Sabtunes.Tests.Fakes;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class MusicBeePlaylistFormatTests
{
    [Fact]
    public void Songs_AreReadInOrder_AlsoWithLongAndJapaneseNames()
    {
        string[] songs = [@"E:\音楽\ん.flac", @"E:\Music\" + new string('a', 200) + ".mp3", @"C:\M\1.ogg", @"E:\音楽\ん.flac"];

        Assert.True(MusicBeePlaylistFormat.TryParse(MusicBeeFile.Create(songs), out var paths));

        Assert.Equal(songs, paths);
    }

    [Fact]
    public void WebAddresses_AreLeftOut()
    {
        Assert.True(MusicBeePlaylistFormat.TryParse(MusicBeeFile.Create("http://radio.example/stream", @"C:\M\1.ogg"), out var paths));
        Assert.Equal([@"C:\M\1.ogg"], paths);
    }

    [Fact]
    public void DamagedFile_IsNotRead_WhereverItEnds()
    {
        var file = MusicBeeFile.Create(@"C:\M\1.ogg", @"C:\M\2.ogg");

        Assert.All(Enumerable.Range(0, file.Length), length => Assert.False(MusicBeePlaylistFormat.TryParse(file[..length], out _)));
        Assert.False(MusicBeePlaylistFormat.TryParse([.. file, 0], out _));
        Assert.False(MusicBeePlaylistFormat.TryParse("#EXTM3U\r\nC:\\M\\1.ogg\r\n and more text behind it"u8.ToArray(), out _));
    }
}
