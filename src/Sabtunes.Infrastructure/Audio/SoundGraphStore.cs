using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Domain;
using Sabtunes.Infrastructure.Artwork;

namespace Sabtunes.Infrastructure.Audio;

/// <summary>
/// Stores one file for each song at <c>sound-graphs\&lt;xx&gt;\&lt;hash&gt;.sound</c>. The hash is that of the song's path,
/// so a changed song replaces its old graph.
/// </summary>
internal sealed partial class SoundGraphStore : ISoundGraphStore
{
    private const string Extension = ".sound";

    // Empty; the time it was written is what counts.
    private const string CleanUpMarker = "last-clean-up";

    private readonly string _root;
    private readonly ILogger<SoundGraphStore> _logger;

    public SoundGraphStore(StoragePaths paths, ILogger<SoundGraphStore> logger)
    {
        _root = paths.SoundGraphRoot;
        _logger = logger;
    }

    public FileStamp? FindStamp(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? new FileStamp(file.Length, file.LastWriteTimeUtc) : null;
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            LogNotReadable(path, ex.Message);
            return null;
        }
    }

    public bool Contains(string path, FileStamp stamp)
    {
        var graphPath = GetGraphPath(path);
        try
        {
            if (!File.Exists(graphPath))
            {
                return false;
            }

            using var file = File.OpenRead(graphPath);
            return SoundGraphFile.IsOf(file, stamp);
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            LogNotReadable(graphPath, ex.Message);
            return false;
        }
    }

    public SoundGraph? Load(string path, FileStamp stamp)
    {
        var graphPath = GetGraphPath(path);
        try
        {
            if (!File.Exists(graphPath))
            {
                return null;
            }

            SoundGraph? graph;
            using (var file = File.OpenRead(graphPath))
            {
                graph = SoundGraphFile.Read(file, stamp);
            }

            MarkUsed(graphPath);
            return graph;
        }
        catch (Exception ex) when (IsFileProblem(ex) || ex is InvalidDataException || ImageDecoding.IsDecodeFailure(ex))
        {
            LogNotReadable(graphPath, ex.Message);
            return null;
        }
    }

    public void Save(string path, FileStamp stamp, SoundGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);

        var graphPath = GetGraphPath(path);
        var temporaryPath = graphPath + ".tmp";
        try
        {
            // Never null: the path always has the folder of its first characters.
            Directory.CreateDirectory(Path.GetDirectoryName(graphPath)!);
            using (var file = File.Create(temporaryPath))
            {
                SoundGraphFile.Write(file, stamp, graph);
            }

            File.Move(temporaryPath, graphPath, overwrite: true);
        }
        catch (Exception ex) when (IsFileProblem(ex) || ImageDecoding.IsDecodeFailure(ex))
        {
            LogNotWritable(graphPath, ex.Message);
            TryDelete(temporaryPath);
        }
    }

    public void Delete(IReadOnlyCollection<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        foreach (var graphPath in paths.Select(GetGraphPath).Where(File.Exists))
        {
            TryDelete(graphPath);
        }
    }

    public void DeleteOthers(IReadOnlyCollection<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        // One that is being written has the name of its graph with something behind it.
        var kept = paths.Select(GetGraphPath).ToList();
        try
        {
            var others = Directory.CreateDirectory(_root)
                .EnumerateFiles($"*{Extension}*", SearchOption.AllDirectories)
                .Where(graph => !kept.Any(path => graph.FullName.StartsWith(path, StringComparison.OrdinalIgnoreCase)));
            foreach (var graph in others)
            {
                TryDelete(graph.FullName);
            }
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            LogNotWritable(_root, ex.Message);
        }
    }

    public DateTime? FindLastCleanUp()
    {
        var marker = new FileInfo(Path.Join(_root, CleanUpMarker));
        return marker.Exists ? marker.LastWriteTimeUtc : null;
    }

    public int DeleteUnused(DateTime limitUtc, CancellationToken cancellationToken)
    {
        try
        {
            // Together with what a crash left half written. The times come with the listing, so no file is opened.
            var count = 0;
            var graphs = Directory.CreateDirectory(_root).EnumerateFiles($"*{Extension}*", SearchOption.AllDirectories);
            foreach (var graph in graphs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (graph.LastWriteTimeUtc < limitUtc && TryDelete(graph.FullName))
                {
                    count++;
                }
            }

            File.WriteAllBytes(Path.Join(_root, CleanUpMarker), []);
            return count;
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            LogNotWritable(_root, ex.Message);
            return 0;
        }
    }

    /// <summary>Gets where the graph of a song is stored. Windows does not tell upper from lower case in paths.</summary>
    internal string GetGraphPath(string path) => HashedPaths.Find(_root, path.ToUpperInvariant(), Extension);

    // A graph is only written again when its song changes, so the time of the last change is free to say when it was last used.
    private void MarkUsed(string graphPath)
    {
        try
        {
            File.SetLastWriteTimeUtc(graphPath, DateTime.UtcNow);
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            LogNotWritable(graphPath, ex.Message);
        }
    }

    private bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (IsFileProblem(ex))
        {
            LogNotWritable(path, ex.Message);
            return false;
        }
    }

    private static bool IsFileProblem(Exception exception) => exception is IOException or UnauthorizedAccessException;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read {Path} for the sound graph: {Reason}")]
    private partial void LogNotReadable(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not store the sound graph {Path}: {Reason}")]
    private partial void LogNotWritable(string path, string reason);
}
