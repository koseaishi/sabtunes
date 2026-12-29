using Microsoft.Extensions.Logging;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Library;

namespace Sabtunes.Core.Application.Tags;

/// <summary>
/// Reads the tags of several files together and changes them. One bad file never stops the others.
/// </summary>
/// <remarks>Blocking file I/O: call from a background thread.</remarks>
public sealed partial class TagEditService
{
    private readonly ITagStore _store;
    private readonly ILogger<TagEditService> _logger;

    /// <summary>Initializes a new instance of the <see cref="TagEditService"/> class.</summary>
    /// <param name="store">Reads and changes files.</param>
    /// <param name="logger">The logger.</param>
    public TagEditService(ITagStore store, ILogger<TagEditService> logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>Reads what files have in common.</summary>
    /// <param name="paths">The files.</param>
    /// <param name="cancellationToken">Stops reading.</param>
    /// <returns>The tags seen together.</returns>
    public TagSheet Read(IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var values = new Dictionary<TagField, string?>();
        var failures = new List<TagFailure>();
        byte[]? firstCover = null;
        var hasFirst = false;
        var hasDifferentCovers = false;
        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Try(path, () => _store.Read(path), failures) is not { } tags)
            {
                continue;
            }

            foreach (var field in Enum.GetValues<TagField>())
            {
                var value = tags.Values.GetValueOrDefault(field, "");
                var isShared = !hasFirst || string.Equals(values[field], value, StringComparison.Ordinal);
                values[field] = isShared ? value : null;
            }

            hasDifferentCovers |= hasFirst && !FileCover.AreSame(firstCover, tags.Cover);
            firstCover ??= tags.Cover;
            hasFirst = true;
        }

        return new TagSheet(values, firstCover, hasDifferentCovers, failures);
    }

    /// <summary>Changes the tags of files. Files that already have the new values are not touched.</summary>
    /// <param name="paths">The files.</param>
    /// <param name="edit">The changes.</param>
    /// <param name="progress">Receives the files done so far; may be <see langword="null"/>.</param>
    /// <returns>The files that could not be changed.</returns>
    public IReadOnlyList<TagFailure> Save(IReadOnlyList<string> paths, TagEdit edit, IProgress<ScanProgress>? progress)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(edit);

        var failures = new List<TagFailure>();
        for (var i = 0; i < paths.Count; i++)
        {
            var path = paths[i];
            Try(path, () => Change(path, edit), failures);
            progress?.Report(new ScanProgress(i + 1, paths.Count));
        }

        LogSaved(paths.Count - failures.Count, failures.Count);
        return failures;
    }

    private TagEdit Change(string path, TagEdit edit)
    {
        var needed = edit.Without(_store.Read(path));
        if (!needed.IsEmpty)
        {
            _store.Write(path, needed);
        }

        return needed;
    }

    private T? Try<T>(string path, Func<T> action, List<TagFailure> failures)
        where T : class
    {
        try
        {
            return action();
        }
        catch (Exception ex) when (ex is TagReadException or TagWriteException)
        {
            LogFileFailed(path, ex.Message);
            failures.Add(new TagFailure(path, ex.Message));
        }
        catch (Exception ex)
        {
            // Per-file boundary: tag libraries throw arbitrary exceptions on damaged tags.
            LogFileFailedUnexpectedly(path, ex);
            failures.Add(new TagFailure(
                path, Phrase.Of("Something unexpected went wrong with this file; the log has the details.")));
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Tags saved in {SavedCount} file(s), {FailedCount} failed")]
    private partial void LogSaved(int savedCount, int failedCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Tags of {Path} could not be edited: {Reason}")]
    private partial void LogFileFailed(string path, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Tags of {Path} could not be edited after an unexpected error")]
    private partial void LogFileFailedUnexpectedly(string path, Exception exception);
}
