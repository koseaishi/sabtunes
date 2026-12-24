using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Tests.Fakes;

internal sealed class FakeAudioFileSource : IAudioFileSource
{
    private readonly Dictionary<string, List<AudioFileInfo>> _filesByRoot = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> UnavailableRoots { get; } = new(StringComparer.OrdinalIgnoreCase);

    public AudioFileInfo AddFile(string root, string relativePath, long size = 100, DateTime? modifiedUtc = null)
    {
        var file = new AudioFileInfo(
            Path.Join(root, relativePath),
            new FileStamp(size, modifiedUtc ?? new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

        if (!_filesByRoot.TryGetValue(root, out var files))
        {
            files = [];
            _filesByRoot[root] = files;
        }

        files.Add(file);
        return file;
    }

    public void RemoveFile(string root, string path) =>
        _filesByRoot[root].RemoveAll(file => string.Equals(file.Path, path, StringComparison.OrdinalIgnoreCase));

    public bool IsAvailable(string root) => !UnavailableRoots.Contains(root);

    public IEnumerable<AudioFileInfo> EnumerateAudioFiles(string root, CancellationToken cancellationToken) =>
        _filesByRoot.TryGetValue(root, out var files) ? files.ToList() : [];

    public IEnumerable<AudioFileInfo> EnumerateFolder(string folder, CancellationToken cancellationToken) =>
        _filesByRoot.Values
            .SelectMany(files => files)
            .Where(file => string.Equals(Path.GetDirectoryName(file.Path), folder, StringComparison.OrdinalIgnoreCase))
            .ToList();
}
