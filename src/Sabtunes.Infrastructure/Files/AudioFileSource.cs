using Sabtunes.Core.Application.Library;
using Sabtunes.Core.Domain;

namespace Sabtunes.Infrastructure.Files;

/// <summary>
/// Finds audio files on the local file system.
/// </summary>
internal sealed class AudioFileSource : IAudioFileSource
{
    internal static readonly IReadOnlySet<string> AudioExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".m4a", ".mp4", ".aac", ".ogg", ".oga", ".opus",
        ".wav", ".wma", ".ape", ".wv", ".aif", ".aiff", ".dsf",
    };

    private static readonly EnumerationOptions WholeTree = CreateOptions(SearchOption.AllDirectories);

    private static readonly EnumerationOptions FolderOnly = CreateOptions(SearchOption.TopDirectoryOnly);

    /// <summary>Tells whether a file is one of the audio formats the library reads.</summary>
    /// <param name="path">The file path.</param>
    /// <returns><see langword="true"/> for audio files.</returns>
    public static bool IsAudioFile(string path) => AudioExtensions.Contains(Path.GetExtension(path));

    public bool IsAvailable(string root) => Directory.Exists(root);

    public IEnumerable<AudioFileInfo> EnumerateAudioFiles(string root, CancellationToken cancellationToken) =>
        Enumerate(root, WholeTree, cancellationToken);

    public IEnumerable<AudioFileInfo> EnumerateFolder(string folder, CancellationToken cancellationToken) =>
        Enumerate(folder, FolderOnly, cancellationToken);

    private static EnumerationOptions CreateOptions(SearchOption depth) => new()
    {
        RecurseSubdirectories = depth == SearchOption.AllDirectories,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    private static IEnumerable<AudioFileInfo> Enumerate(
        string folder,
        EnumerationOptions options,
        CancellationToken cancellationToken)
    {
        // FileInfo from directory enumeration already carries size and times, so no extra disk hit per file.
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (AudioExtensions.Contains(file.Extension))
            {
                yield return new AudioFileInfo(file.FullName, new FileStamp(file.Length, file.LastWriteTimeUtc));
            }
        }
    }
}
