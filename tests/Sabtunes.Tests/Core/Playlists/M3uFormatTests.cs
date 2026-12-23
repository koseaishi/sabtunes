using Sabtunes.Core.Application.Playlists;

namespace Sabtunes.Tests.Core.Playlists;

public sealed class M3uFormatTests
{
    [Fact]
    public void Parse_ReadsAbsoluteRelativeAndFileUrls()
    {
        var text = "\uFEFF#EXTM3U\r\n#EXTINF:123,Artist - Song\r\nD:\\Music\\a.flac\r\n\r\nsub\\b.mp3\n"
            + "file:///D:/Music/c%20d.flac\nhttp://radio.example/stream\n../e.flac\n";

        var paths = M3uFormat.Parse(text, @"D:\Lists");

        Assert.Equal([@"D:\Music\a.flac", @"D:\Lists\sub\b.mp3", @"D:\Music\c d.flac", @"D:\e.flac"], paths);
    }

    [Fact]
    public void Write_ThenParse_RoundTrips()
    {
        var tracks = new[] { TestTracks.Create(@"D:\Music\01 Ä.flac"), TestTracks.Create(@"D:\Music\02.flac") };

        var text = M3uFormat.Write(tracks);

        Assert.StartsWith("#EXTM3U", text, StringComparison.Ordinal);
        Assert.Contains("#EXTINF:180,Artist - 01 Ä", text, StringComparison.Ordinal);
        Assert.Equal(tracks.Select(track => track.Path), M3uFormat.Parse(text, @"C:\"));
    }
}
