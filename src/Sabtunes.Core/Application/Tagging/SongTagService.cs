using Sabtunes.Core.Application.Sound;

namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// The tags of the library's songs, and changes the user makes to them. Can be used from any thread.
/// </summary>
public sealed class SongTagService : IDisposable
{
    private readonly ITagModel _model;
    private readonly ISongSoundRepository _sounds;
    private readonly ISongTagEditRepository _edits;
    private readonly SemaphoreSlim _saving = new(1, 1);

    // Putting the tags together takes a moment, so they are kept until something changes.
    private Snapshot? _latest;

    // Raised by every change, so tags put together from what was there before it are not kept.
    private int _version;

    /// <summary>Initializes a new instance of the <see cref="SongTagService"/> class.</summary>
    /// <param name="model">Knows the tags.</param>
    /// <param name="sounds">Keeps what the model heard.</param>
    /// <param name="edits">Keeps what the user changed.</param>
    public SongTagService(ITagModel model, ISongSoundRepository sounds, ISongTagEditRepository edits)
    {
        _model = model;
        _sounds = sounds;
        _edits = edits;
    }

    /// <summary>Gets the tags. Reads the database when something changed, so call it off the UI thread.</summary>
    /// <returns>The tags as they are now.</returns>
    public SongTags GetTags()
    {
        var version = Volatile.Read(ref _version);
        if (Volatile.Read(ref _latest) is { } latest && latest.Version == version)
        {
            return latest.Tags;
        }

        var tags = new SongTags(_model.Tags, _sounds.GetTagScores(), _edits.GetEdits());
        Volatile.Write(ref _latest, new Snapshot(version, tags));
        return tags;
    }

    /// <summary>Has the tags read again when they are needed next.</summary>
    public void Refresh() => Interlocked.Increment(ref _version);

    /// <summary>Gives songs a tag, or takes it from them. Their files are not changed.</summary>
    /// <param name="edits">The changes. They are stored in the order they are asked for.</param>
    /// <returns>A task that completes once they are stored.</returns>
    public async Task EditAsync(IReadOnlyCollection<SongTagEdit> edits)
    {
        await _saving.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() => _edits.Save(edits)).ConfigureAwait(false);
            Refresh();
        }
        finally
        {
            _saving.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _saving.Dispose();

    private sealed record Snapshot(int Version, SongTags Tags);
}
