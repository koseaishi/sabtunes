namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// Stores the tags the user gave songs or took from them.
/// </summary>
/// <remarks>Blocks; call it off the UI thread.</remarks>
public interface ISongTagEditRepository
{
    /// <summary>Gets all edits.</summary>
    /// <returns>At most one for each song and tag.</returns>
    IReadOnlyList<SongTagEdit> GetEdits();

    /// <summary>Stores edits, in place of earlier ones for the same song and tag.</summary>
    /// <param name="edits">The edits.</param>
    void Save(IReadOnlyCollection<SongTagEdit> edits);
}
