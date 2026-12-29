using Microsoft.Extensions.Logging;

namespace Sabtunes.Plugins.Converter;

/// <summary>
/// Brings along the covers that lie beside the songs, such as <c>cover.jpg</c>.
/// </summary>
/// <param name="logger">The plugin's log.</param>
internal sealed partial class FolderCovers(ILogger logger)
{
    private static readonly string[] Names = ["cover", "folder", "front"];
    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png"];

    private readonly ILogger _logger = logger;
    private readonly HashSet<(string From, string To)> _done = [];
    private readonly object _gate = new();

    /// <summary>Copies the covers of a song's folder to where the converted song is, once for each folder. Songs converted at
    /// the same time wait for each other. Blocks while it copies.</summary>
    /// <param name="song">A converted song.</param>
    /// <param name="folder">The folder the song's name starts from.</param>
    public void Copy(SongToConvert song, string folder)
    {
        // Never null: both are files in some folder.
        var from = Path.GetDirectoryName(song.Path)!;
        var to = Path.GetDirectoryName(Path.Join(folder, song.Name))!;
        lock (_gate)
        {
            if (!_done.Add((from, to)))
            {
                return;
            }

            foreach (var file in Names.SelectMany(name => Extensions.Select(extension => name + extension)))
            {
                CopyOne(Path.Join(from, file), Path.Join(to, file));
            }
        }
    }

    private void CopyOne(string source, string destination)
    {
        if (!File.Exists(source) || File.Exists(destination))
        {
            return;
        }

        try
        {
            var unfinished = destination + SongConverter.UnfinishedExtension;
            File.Copy(source, unfinished, overwrite: true);
            File.Move(unfinished, destination);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogNotCopied(source, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The cover {Path} could not be copied: {Reason}")]
    private partial void LogNotCopied(string path, string reason);
}
