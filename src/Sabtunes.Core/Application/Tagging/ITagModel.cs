namespace Sabtunes.Core.Application.Tagging;

/// <summary>
/// Tells from its sound which tags fit a song.
/// </summary>
public interface ITagModel
{
    /// <summary>Gets the tags the model knows; none when it is not installed.</summary>
    IReadOnlyList<SongTag> Tags { get; }

    /// <summary>Scores a piece of music. Works on several threads at once.</summary>
    /// <param name="patches">Patches from <see cref="TagModelInput"/>, one after the other.</param>
    /// <returns>How well each of the <see cref="Tags"/> fits, from 0 to 1, on average over the patches.</returns>
    float[] Score(float[] patches);

    /// <summary>Frees the memory the model needs, which is a lot, until the next song is scored.</summary>
    void Unload();
}
