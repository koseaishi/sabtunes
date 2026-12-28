using Sabtunes.Core.Application.Sound;
using Sabtunes.Core.Application.Tagging;

namespace Sabtunes.Tests.Fakes;

/// <summary>Changed tags kept in memory.</summary>
internal sealed class InMemorySongTagEdits : ISongTagEditRepository
{
    private readonly List<SongTagEdit> _edits = [];

    /// <summary>Gets or sets what happens after the edits were read, before they are returned.</summary>
    public Action Read { get; set; } = () => { };

    /// <summary>Gets or sets whether saving fails.</summary>
    public bool IsLocked { get; set; }

    public IReadOnlyList<SongTagEdit> GetEdits()
    {
        var edits = _edits.ToList();
        Read();
        return edits;
    }

    public void Save(IReadOnlyCollection<SongTagEdit> edits)
    {
        if (IsLocked)
        {
            throw new IOException("Locked");
        }

        _edits.RemoveAll(old => edits.Any(edit => edit.Path == old.Path && edit.Tag == old.Tag));
        _edits.AddRange(edits);
    }

    /// <summary>Makes a tag service without a model.</summary>
    /// <param name="sounds">The songs' sounds.</param>
    /// <returns>The service.</returns>
    public static SongTagService CreateService(ISongSoundRepository? sounds = null) =>
        new(new FakeTagModel(), sounds ?? new InMemorySongSounds(), new InMemorySongTagEdits());
}
