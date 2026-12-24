using Sabtunes.Infrastructure.Files;

namespace Sabtunes.Tests.Infrastructure;

public sealed class AudioFileSourceTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly AudioFileSource _source = new();

    public AudioFileSourceTests()
    {
        Directory.CreateDirectory(Path.Join(_directory.Path, "Disc 2"));
        File.WriteAllText(Path.Join(_directory.Path, "01.flac"), "");
        File.WriteAllText(Path.Join(_directory.Path, "cover.jpg"), "");
        File.WriteAllText(Path.Join(_directory.Path, "Disc 2", "02.flac"), "");
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void EnumerateAudioFiles_IncludesSubfolders() =>
        Assert.Equal(["01.flac", "02.flac"], _source.EnumerateAudioFiles(_directory.Path, default).Select(file => Path.GetFileName(file.Path)).Order());

    [Fact]
    public void EnumerateFolder_LeavesSubfoldersOut() =>
        Assert.Equal(["01.flac"], _source.EnumerateFolder(_directory.Path, default).Select(file => Path.GetFileName(file.Path)));
}
