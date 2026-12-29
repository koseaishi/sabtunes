using Sabtunes.Core.Domain;

namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Keeps the graphs of songs, so each has to be measured only once. Problems are logged and count as nothing stored.
/// </summary>
public interface ISoundGraphStore
{
    /// <summary>Finds out which version of a file there is.</summary>
    /// <param name="path">The audio file.</param>
    /// <returns>Its stamp, or <see langword="null"/> when there is no such file.</returns>
    FileStamp? FindStamp(string path);

    /// <summary>Tells whether the graph of a file is stored, which does not count as using it.</summary>
    /// <param name="path">The audio file.</param>
    /// <param name="stamp">The version of it.</param>
    /// <returns><see langword="true"/> if it is stored of this version.</returns>
    bool Contains(string path, FileStamp stamp);

    /// <summary>Gets the graph of a file, which counts as using it.</summary>
    /// <param name="path">The audio file.</param>
    /// <param name="stamp">The version of it.</param>
    /// <returns>The graph, or <see langword="null"/> when none is stored of this version.</returns>
    SoundGraph? Load(string path, FileStamp stamp);

    /// <summary>Stores the graph of a file in place of an older one.</summary>
    /// <param name="path">The audio file.</param>
    /// <param name="stamp">The version that was measured.</param>
    /// <param name="graph">The graph.</param>
    void Save(string path, FileStamp stamp, SoundGraph graph);

    /// <summary>Deletes the graphs of files that are gone.</summary>
    /// <param name="paths">The audio files.</param>
    void Delete(IReadOnlyCollection<string> paths);

    /// <summary>Deletes every graph but those of some files.</summary>
    /// <param name="paths">The audio files whose graphs stay.</param>
    void DeleteOthers(IReadOnlyCollection<string> paths);

    /// <summary>Finds out when <see cref="DeleteUnused"/> last went through all graphs.</summary>
    /// <returns>The time in UTC, or <see langword="null"/> if it never did.</returns>
    DateTime? FindLastCleanUp();

    /// <summary>Deletes the graphs that were not used for a long time.</summary>
    /// <param name="limitUtc">Those last used before this are deleted.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>How many were deleted.</returns>
    int DeleteUnused(DateTime limitUtc, CancellationToken cancellationToken);
}
