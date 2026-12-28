namespace Sabtunes.Core.Application.Sound;

/// <summary>
/// Stores what the songs of the library sound like.
/// </summary>
/// <remarks>Blocks; call it off the UI thread.</remarks>
public interface ISongSoundRepository
{
    /// <summary>Gets the sound of every song that was measured.</summary>
    /// <returns>The sounds by file path (case-insensitive).</returns>
    IReadOnlyDictionary<string, SongSound> GetSounds();

    /// <summary>Gets the songs of the library not measured yet, or changed since.</summary>
    /// <returns>The files.</returns>
    IReadOnlyList<SongFile> GetUnmeasured();

    /// <summary>Gets how well each tag of the model fits every song, in the model's order.</summary>
    /// <returns>The scores by file path (case-insensitive).</returns>
    IReadOnlyDictionary<string, Half[]> GetTagScores();

    /// <summary>Gets the songs the tag model has not heard yet, with all of <see cref="GetUnmeasured"/>.</summary>
    /// <returns>The files.</returns>
    IReadOnlyList<SongFile> GetUntagged();

    /// <summary>Stores songs in one transaction. One without a sound is not tried again until its file changes.</summary>
    /// <param name="songs">The songs.</param>
    void Save(IReadOnlyCollection<MeasuredSong> songs);
}
